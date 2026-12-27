using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 // One operation already simulated, as the wallet sees it. Score, Signal and Row were known when it was bought. Exit and Net were not.
 public struct SizedTrade {public DateTime Entry,Exit,Signal;public double Net,Score;public int Row;public string Address;}

 // Simple estimate of how many of the isolated operations a wallet could have made with one entry size, and what they would do to its balance.
 // It does not see open losses, prices during the operation, partial sales or quarantine. SizeWallet, below, follows the rules of the agent.
 public sealed class SizedWallet {
  public int Taken,Refused;public double Net,Drawdown,DrawdownPct,Exposure;public string Limit;public readonly List<string> Bought=new List<string>();
  public static double Start(string book){return book==PortfolioRules.Shared?300:100;}
  // Purchases at the same time follow the agent: higher score first, then the order of the capture. Nothing that happens later may decide who gets the money.
  public static IEnumerable<SizedTrade> Order(IEnumerable<SizedTrade> trades){return trades.OrderBy(x=>x.Entry).ThenByDescending(x=>x.Score).ThenBy(x=>x.Signal).ThenBy(x=>x.Row).ThenBy(x=>x.Address,StringComparer.OrdinalIgnoreCase);}
  // Only filled for the risk study: how often each limit was reached, how long the balance stayed below its peak, and whether it came back from the largest fall.
  public bool HitDaily,HitStreak,HitFall,Recovered=true;public int Losses,Overlap,NoRoom;public TimeSpan Under;
  // scale multiplies the limits written in dollars. 1 keeps the settings in use.
  public static SizedWallet Of(IEnumerable<SizedTrade> trades,double amount,ReplaySettings s,double start,double scale){return Walk(Order(trades).ToArray(),amount,s,start,scale,true);}
  // The trades must already be in Order.
  public static SizedWallet Walk(IList<SizedTrade> trades,double amount,ReplaySettings s,double start,double scale,bool names){
   var w=new SizedWallet();var open=new List<SizedTrade>();var why=new Dictionary<string,int>();double cash=start,peak=start,dayPnl=0;int streak=0,run=0;DateTime day=DateTime.MinValue,top=trades.Count==0?DateTime.MinValue:trades[0].Entry,last=top;
   Action<DateTime> roll=t=>{var d=t.ToLocalTime().Date;if(d!=day){day=d;dayPnl=0;streak=0;}};
   Action<DateTime> close=until=>{while(true){
     int k=-1;for(int i=0;i<open.Count;i++)if(open[i].Exit<=until&&(k<0||open[i].Exit<open[k].Exit))k=i;if(k<0)return;var t=open[k];open.RemoveAt(k);
     roll(t.Exit);cash+=amount+t.Net;w.Net+=t.Net;dayPnl+=t.Net;streak=t.Net<0?streak+1:0;run=t.Net<0?run+1:0;w.Losses=Math.Max(w.Losses,run);double equity=cash+open.Count*amount;last=t.Exit;
     if(equity>=peak){peak=equity;top=t.Exit;}else if(t.Exit-top>w.Under)w.Under=t.Exit-top;if(equity>=peak)w.Recovered=true;else if(peak-equity>w.Drawdown)w.Recovered=false;double pct=peak>0?(peak-equity)/peak*100:0;
     w.Drawdown=Math.Max(w.Drawdown,peak-equity);w.DrawdownPct=Math.Max(w.DrawdownPct,pct);w.HitDaily|=dayPnl<=-s.DailyLoss*scale;w.HitStreak|=streak>=s.LossStreak;w.HitFall|=pct>=s.MaxDrawdown;}};
   foreach(var t in trades){
    close(t.Entry);roll(t.Entry);double fall=peak>0?(1-(cash+open.Count*amount)/peak)*100:0;
    // Same order of the rules as in the agent.
    string no=dayPnl<=-s.DailyLoss*scale||streak>=s.LossStreak?SizeWallet.Daily:(open.Count+1)*amount>s.Exposure*scale?SizeWallet.Limit:fall>=s.MaxDrawdown?SizeWallet.Fall:open.Count>=s.MaxPositions?SizeWallet.Places:cash<amount?SizeWallet.Money:null;
    if(no!=null){w.Refused++;if(no==SizeWallet.Limit)w.NoRoom++;if(names){int n;why.TryGetValue(no,out n);why[no]=n+1;}continue;}
    open.Add(t);if(names)w.Bought.Add(t.Address);cash-=amount;w.Taken++;w.Overlap=Math.Max(w.Overlap,open.Count);w.Exposure=Math.Max(w.Exposure,open.Count*amount);
   }
   close(DateTime.MaxValue);w.Limit=why.Count==0?null:why.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).First().Key;return w;
  }
 }

 // The wallet with one entry size, by the rules of the agent: the replay itself, over the same captures, with its queue, partial sales, open losses,
 // quotes, quarantine and limits. Nothing is written again here. Only the amount and, when asked, the limits in dollars change.
 public sealed class SizeWallet {
  public const string Daily="perda diária ou sequência",Limit="exposição",Fall="drawdown máximo",Places="posições abertas",Money="saldo",Quote="posição sem cotação",Pool="liquidez suspeita";
  public ReplayResult Result;public ReplayTrace Trace;
  public int Bought{get{return Trace.Trades.Count;}} public int Offered{get{return Trace.Offered.Count;}}
  // Part of the captures with an open position in which some position had no price. The agent stops buying then, and so does this.
  public double Blind{get{return Trace.Held==0?0:(double)Trace.Unvalued/Trace.Held;}}
  public string Issue{get{return Bought==0?"Sem compra":Result.Open>0||!Result.Complete?"Termina com posição aberta":Blind>LabReport.MaxMissing?"Posição sem preço em "+Math.Round(Blind*100)+"% das capturas":Result.Missing>0?"Saída com lacuna: "+Result.Missing:null;}}
  static string Name(string rule){switch(rule){case "Limite diario ou sequencia de perdas":return Daily;case "Limite de exposicao":return Limit;case "Drawdown maximo":return Fall;case "Limite de posicoes":return Places;case "Saldo virtual insuficiente":return Money;case "Posicao sem cotacao recente":return Quote;case "Liquidez suspeita":return Pool;default:return Names.Human(rule).ToLowerInvariant();}}
  // Tokens never bought that each rule refused. A token may have met more than one rule.
  public KeyValuePair<string,int>[] Barred{get{var got=new HashSet<string>(Trace.Trades.Select(t=>t.Address),StringComparer.OrdinalIgnoreCase);return Trace.Refused.Select(x=>new KeyValuePair<string,int>(Name(x.Key),x.Value.Count(a=>!got.Contains(a)))).Where(x=>x.Value>0).OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).ToArray();}}
  public static SizeWallet Of(MarketFrame[] frames,string book,ReplaySettings s,double amount,double scale){
   var x=s.Copy();x.Amount=amount;x.CheckCost=amount!=s.Amount;x.Exposure*=scale;x.DailyLoss*=scale;var w=new SizeWallet{Trace=new ReplayTrace()};w.Result=ReplayEngine.Run(frames,book,"tamanho",x,w.Trace);return w;
  }
 }

 public sealed class SizeRow {
  public double Amount;public int Trades,Wins,Partials;public double Gross,Net,Gas,Variable,Impact,Blocked,Low;public double? BreakEven;
  // Net result when the network fee, the slippage or both double. First with the same orders, which is the effect of the cost alone. Then with the whole
  // simulation again: a higher cost brings the net stop closer, so the exit may change, for better or worse.
  public double GasTwice,SlipTwice,BothTwice,GasAgain,SlipAgain,BothAgain;public SizedWallet Now,Scaled;public SizeWallet Agent,AgentScaled;public SizedTrade[] Operations;
  public double Cost{get{return Gas+Variable+Impact+Blocked;}}
  public double? Mean(double sum){return Trades==0?(double?)null:sum/Trades;}
  public double? Percent(double sum){return Trades==0?(double?)null:sum/Trades/Amount*100;}
 }

 // The same operations with other entry sizes. Each size runs the whole simulation again, because the stop and the target look at the net result, and
 // the network fee weighs less on a larger entry: the exit itself may change. Nothing is chosen here, and the amount in use is never changed.
 public sealed class LabSizes {
  public static readonly double[] Amounts={5,10,15,25,50};
  public readonly List<SizeRow> Rows=new List<SizeRow>();public int Trades,Unknown,NoEntry;public double Current,Start;public bool Moved;
  // Total counts every opportunity of the source. NoQuote and Unknown are the ones without an answer; NoEntry is an answer.
  public int Total,NoQuote,Groups,BadFiles,Absent,Holes;public bool FramesLost;public TimeSpan HoleTime;public readonly Dictionary<string,int> Reasons=new Dictionary<string,int>(),Refusals=new Dictionary<string,int>();
  public double? Coverage{get{return Total==0?(double?)null:100.0*(Trades+NoEntry)/Total;}}
  public string[] Issues{get{
   var x=new List<string>();if(Trades==0)x.Add("Sem dados");else if(Trades<LabReport.MinDevelop)x.Add("Amostra insuficiente: "+Trades+" de "+LabReport.MinDevelop);else if(Groups<LabReport.MinGroups)x.Add("Amostra insuficiente: "+Groups+" de "+LabReport.MinGroups+" horas distintas");
   if(Total>0&&NoQuote+Unknown>Total*LabReport.MaxMissing)x.Add("Cobertura insuficiente: "+Math.Floor(Coverage.Value)+"% de "+(100-LabReport.MaxMissing*100)+"%");
   int files=BadFiles+Absent;if(files>0)x.Add("Capturas perdidas: "+files+(files==1?" arquivo":" arquivos"));if(FramesLost)x.Add("Capturas do Replay danificadas");return x.ToArray();}}
  public string Issue{get{var x=Issues;return x.Length==0?null:string.Join("; ",x);}}
  static void Count(Dictionary<string,int> map,string key){int n;map.TryGetValue(key,out n);map[key]=n+1;}
  void Skip(LabOutcome o){Unknown++;Count(Reasons,o==null||o.State==LabState.Open?"capturas terminaram antes do desfecho":o.State==LabState.Gap?"lacuna nas capturas com a posição aberta":o.State==LabState.NoData?o.Why:"resultado conhecido só em alguns valores");}
  public static string List(IEnumerable<KeyValuePair<string,int>> map){return string.Join("; ",map.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+": "+x.Value));}
  static ReplaySettings With(ReplaySettings s,double amount,double gas,double slip){var x=s.Copy();x.Amount=amount;x.Gas*=gas;x.Slip=Math.Min(99,x.Slip*slip);return x;}
  public static LabSizes Of(IEnumerable<LabCase> cases,ReplaySettings s,string book,StoryLog stories,Func<bool> stop=null,LabReport from=null,MarketFrame[] frames=null){
   var list=cases.ToArray();var r=new LabSizes{Current=s.Amount,Start=SizedWallet.Start(book),Total=list.Length};
   if(from!=null){r.Total=from.Total;r.NoQuote=from.NoQuote;r.BadFiles=from.BadFiles;r.Absent=from.Absent;r.FramesLost=from.FramesLost;r.Holes=from.Holes;r.HoleTime=from.HoleTime;foreach(var x in from.Excluded)r.Reasons[x.Key]=x.Value;}var amounts=Amounts.Concat(new[]{s.Amount}).Where(a=>a>0).Distinct().OrderBy(a=>a).ToArray();var original=new LabVariant();
   var plans=amounts.Select(a=>new[]{With(s,a,1,1),With(s,a,2,1),With(s,a,1,2),With(s,a,2,2)}).ToArray();var kept=new List<LabOutcome[][]>();var at=new List<LabCase>();
   foreach(var c in list){
    if(stop!=null&&stop())return null;if(!c.Ended){r.Skip(null);continue;}
    var all=plans.Select(p=>p.Select((x,i)=>LabRun.Of(c,original,x,stories,i==0)).ToArray()).ToArray();
    // An operation enters only when every size and every cost has a known result, so that all lines describe the same operations.
    var gap=all.SelectMany(p=>p).FirstOrDefault(o=>!o.Known);if(gap!=null){r.Skip(gap);continue;}if(all.All(p=>p.All(o=>o.State==LabState.NoEntry))){r.NoEntry++;Count(r.Refusals,all[0][0].Why);continue;}
    if(all.Any(p=>p.Any(o=>o.State==LabState.NoEntry))){r.Skip(all[0][0]);continue;}
    kept.Add(all);at.Add(c);if(all.Any(p=>p[0].Exit!=all[0][0].Exit||p[0].Partial!=all[0][0].Partial))r.Moved=true;
   }
   r.Trades=kept.Count;r.Groups=at.Select(c=>c.Signal.Ticks/TimeSpan.TicksPerHour).Distinct().Count();
   for(int i=0;i<amounts.Length;i++){
    var row=new SizeRow{Amount=amounts[i],Trades=kept.Count};var even=new List<double>();var trades=new List<SizedTrade>();
    for(int n=0;n<kept.Count;n++){
     var k=kept[n];var o=k[i][0];var a=o.In;var b=o.Out;row.Net+=o.Net;row.Gas+=a.Gas+b.Gas;row.Variable+=a.Fee+a.Tax+a.Slip+b.Fee+b.Tax+b.Slip;row.Impact+=a.Impact+b.Impact;row.Blocked+=b.Blocked;row.Gross+=o.Net+a.Total()+b.Total();
     if(o.Net>0)row.Wins++;if(o.Partial)row.Partials++;row.Low=Math.Min(row.Low,o.Low);if(o.BreakEven.HasValue)even.Add(o.BreakEven.Value);row.GasTwice+=LabFill.Net(o.Fills,plans[i][1]);row.SlipTwice+=LabFill.Net(o.Fills,plans[i][2]);row.BothTwice+=LabFill.Net(o.Fills,plans[i][3]);row.GasAgain+=k[i][1].Net;row.SlipAgain+=k[i][2].Net;row.BothAgain+=k[i][3].Net;
     trades.Add(new SizedTrade{Entry=o.Entry,Exit=o.Exit,Net=o.Net,Score=o.Score,Row=o.Row,Signal=at[n].Signal,Address=at[n].Address});}
    row.Operations=trades.ToArray();row.BreakEven=ReportMath.Median(even.Select(v=>(double?)v).ToArray());row.Now=SizedWallet.Of(trades,row.Amount,s,r.Start,1);double scale=Math.Max(1,row.Amount/s.Amount);row.Scaled=scale==1?row.Now:SizedWallet.Of(trades,row.Amount,s,r.Start,scale);
    if(frames!=null){if(stop!=null&&stop())return null;row.Agent=SizeWallet.Of(frames,book,s,row.Amount,1);row.AgentScaled=scale==1?row.Agent:SizeWallet.Of(frames,book,s,row.Amount,scale);}r.Rows.Add(row);
   }
   return r;
  }
 }

 public partial class MainForm {
  Grid sizeResults,sizeLimits,sizeWallets;Label sizeState,sizeAdvice;
  const string SizeRules="Bruto é o efeito do preço sobre a quantidade comprada; líquido desconta todos os custos. Cada tamanho repete a simulação inteira, porque o stop e o alvo olham o resultado líquido. O impacto supõe pool comum, com metade da liquidez em cada lado. Os custos são as premissas configuradas, não valores medidos na rede. Nada aqui muda o valor de entrada.";
  Control BuildSizes(){
   sizeResults=G("Entrada","Operações","Acertos","Bruto médio","Líquido médio","Retorno líquido","Alta para empatar","Pior momento","Gás em dobro","Desvio em dobro","Os dois","Situação").Widths(100,78,64,84,92,98,112,92,92,104,72,200).Right(1,2,3,4,5,6,7,8,9,10);sizeResults.Empty="Execute a comparação para ver as mesmas operações com cada valor de entrada.";
   sizeLimits=G("Entrada","Fixo","Variável","Impacto","Total","% entrada").Widths(70,72,76,72,72,82).Right(1,2,3,4,5);sizeLimits.Empty="Custos médios por operação, em dólares.";
   sizeWallets=G("Entrada","Carteira e limites","Compras","Resultado","Exposição","Juntas","Drawdown","O que mais barrou","Situação").Widths(70,164,92,78,78,54,114,196,124).Right(2,3,4,5,6);sizeWallets.Empty="Efeito dos limites da carteira em cada valor de entrada.";
   sizeState=L("");sizeAdvice=L("");sizeState.MaximumSize=sizeAdvice.MaximumSize=new Size(Theme.S(1150),0);var body=new Deck(true,8);var low=new Deck(false,8);low.Add(Frame(sizeLimits),1,380).Add(Frame(sizeWallets),2,560);body.Add(Frame(sizeResults),1,170).Add(low,1.2,190);
   return Stack(body,Strip(B("Comparar tamanhos",RunLab,Tone.Primary,"play"),B("Exportar CSV",()=>{if(lab==null||lab.Sizes==null)Notify("Execute a comparação antes de exportar.","info",Theme.Cyan,false);else SaveCsv("bnb-laboratorio-tamanhos.csv",WriteSizes);},Tone.Quiet,"download"),sizeAdvice),Strip(sizeState));
  }
  const string Bounds="Agente: as regras do agente, repetidas pelo Replay sobre as mesmas capturas. Estimativa: conta simples com as operações isoladas. Proporcionais: exposição e perda diária multiplicadas na mesma proporção da entrada. Posições, saldo e porcentagens não mudam.";
  static string Dollars(double v){return "US$ "+v.ToString("0.##",CultureInfo.GetCultureInfo("pt-BR"));}
  static string Fell(SizedWallet w){return w.Taken==0?Fmt.None:Fmt.Money(w.Drawdown)+" ("+Fmt.Pct(w.DrawdownPct,0)+")";}
  void RenderSizes(){
   if(sizeResults==null||!Showing("Laboratório")||labPages.Index!=8)return;sizeAdvice.ForeColor=Theme.Text2;sizeState.ForeColor=Theme.Text3;sizeState.Text=SizeRules;
   if(labBusy){sizeAdvice.Text="Comparando em segundo plano…";return;}
   var r=lab==null?null:lab.Sizes;if(r==null){sizeResults.Sync(new GridRow[0]);sizeLimits.Sync(new GridRow[0]);sizeWallets.Sync(new GridRow[0]);sizeAdvice.Text=labIssue??(lab==null?"Usa a carteira e a origem escolhidas na aba Estratégias.":lab.Issue);if(labIssue!=null||lab!=null)sizeAdvice.ForeColor=Theme.Amber;return;}
   Func<double,string> name=a=>Dollars(a)+(a==r.Current?" (atual)":"");string issue=r.Issue;Func<SizeRow,double,string> again=(x,v)=>"Mesmas ordens, só com o custo maior. Refazendo a simulação, em que o custo também antecipa o stop: "+Cents(x.Mean(v))+".";
   sizeResults.Sync(r.Rows.Select(x=>{var row=new GridRow(x.Amount,name(x.Amount),x.Trades,x.Trades==0?Fmt.None:Fmt.Pct(100.0*x.Wins/x.Trades,0),Cents(x.Mean(x.Gross)),Cents(x.Mean(x.Net)),Fmt.Change(x.Percent(x.Net)),x.BreakEven.HasValue?Fmt.Pct(x.BreakEven,2):Fmt.None,x.Trades==0?Fmt.None:Cents(x.Low),Cents(x.Mean(x.GasTwice)),Cents(x.Mean(x.SlipTwice)),Cents(x.Mean(x.BothTwice)),issue??"Comparável").Key(0,x.Amount).Tip(7,"Maior perda de uma única operação enquanto estava aberta.").Tip(8,again(x,x.GasAgain)).Tip(9,again(x,x.SlipAgain)).Tip(10,again(x,x.BothAgain)).Tip(11,issue??"").Tint(11,issue==null?Theme.Text2:Theme.Amber);
    if(x.Trades>0)row.Tint(3,Sign(x.Gross)).Tint(4,Sign(x.Net)).Tint(5,Sign(x.Net)).Tint(8,Sign(x.GasTwice)).Tint(9,Sign(x.SlipTwice)).Tint(10,Sign(x.BothTwice));return row;}).ToArray());
   Func<double?,string> cost=v=>v.HasValue?v.Value.ToString("0.0000",CultureInfo.InvariantCulture):Fmt.None;
   sizeLimits.Sync(r.Rows.Select(x=>new GridRow(x.Amount,Dollars(x.Amount),cost(x.Mean(x.Gas)),cost(x.Mean(x.Variable)),cost(x.Mean(x.Impact)),cost(x.Mean(x.Cost)),x.Trades==0?Fmt.None:Fmt.Pct(x.Percent(x.Cost),2)).Key(0,x.Amount).Tip(1,"Custo de rede, cobrado em cada ordem. Uma venda parcial paga mais uma vez.").Tip(2,"Taxa da DEX, imposto do token e desvio de preço.")).ToArray());
   var wallets=new List<GridRow>();for(int k=0;k<4;k++)foreach(var x in r.Rows){bool own=k<2,scaled=k%2==1;if(scaled&&x.Amount<=r.Current||own&&x.Agent==null)continue;string key=k+"|"+x.Amount.ToString(CultureInfo.InvariantCulture),kind=(own?"Agente, ":"Estimativa, ")+(scaled?"proporcionais":"atuais");
    if(own){var w=scaled?x.AgentScaled:x.Agent;string flaw=w.Issue;var no=w.Barred;bool any=w.Bought>0;wallets.Add(new GridRow(key,Dollars(x.Amount),kind,w.Bought+" de "+w.Offered,any?Cents(w.Result.Pnl):Fmt.None,any?Fmt.Money(w.Trace.Exposure):Fmt.None,any?w.Trace.Together.ToString():Fmt.None,any?Fmt.Money(w.Trace.Drawdown)+" ("+Fmt.Pct(w.Result.Drawdown,0)+")":Fmt.None,no.Length==0?Fmt.None:no[0].Key+" ("+no[0].Value+")",flaw??"Reproduzida").Key(0,x.Amount).Tip(1,Bounds).Tint(0,x.Amount==r.Current?Theme.Cyan:Theme.Text).Tip(2,"Compras feitas e tokens que passaram pelos filtros nas capturas.").Tip(3,"Só operações encerradas. "+w.Result.Open+" ainda abertas.").Tip(4,"Maior valor entre custo e saída estimada, somado nas posições abertas, como no agente.").Tip(6,"Inclui a perda das posições abertas.").Tip(7,no.Length==0?"":LabSizes.List(no)+". Um token pode ter encontrado mais de uma regra.").Tint(8,flaw==null?Theme.Text2:Theme.Amber).Tip(8,flaw??"Mesmo código do Replay, sobre as mesmas capturas."));}
    else{var w=scaled?x.Scaled:x.Now;bool any=w.Taken>0;wallets.Add(new GridRow(key,Dollars(x.Amount),kind,w.Taken+" de "+x.Trades,any?Cents(w.Net):Fmt.None,any?Fmt.Money(w.Exposure):Fmt.None,Fmt.None,Fell(w),w.Limit??Fmt.None,"Simplificada").Key(0,x.Amount).Tip(1,Bounds).Tint(0,x.Amount==r.Current?Theme.Cyan:Theme.Text).Tip(8,"Não vê perda aberta, venda parcial, falta de cotação nem quarentena.").Tip(2,"Só as operações comparáveis da lista de cima.").Tip(6,"Só ao encerrar as operações, a partir de "+Dollars(r.Start)+".").Tint(1,Theme.Text3).Tint(8,Theme.Text3));}}
   sizeWallets.Sync(wallets.ToArray());
   sizeAdvice.Text=(issue??"Comparação descritiva")+". De "+r.Total+" oportunidades: "+r.Trades+" comparáveis, "+r.NoEntry+" sem compra, "+r.NoQuote+" sem cotação e "+r.Unknown+" incompletas. Cobertura de "+Fmt.Pct(r.Coverage,1)+"."+(r.Moved?" Em algumas, o tamanho mudou o momento da saída.":"");sizeAdvice.ForeColor=issue==null?Theme.Text2:Theme.Amber;
   sizeState.Text=Names.Label(lab.Book)+", "+lab.Source.ToLowerInvariant()+". "+(r.Reasons.Count>0?"Excluídas por falta de dados: "+LabSizes.List(r.Reasons)+". ":"")+(r.Refusals.Count>0?"Sem compra: "+LabSizes.List(r.Refusals.Select(x=>new KeyValuePair<string,int>(Names.Human(x.Key),x.Value)))+". ":"")+(lab.OtherEngine>0?"De outra versão do motor, fora da conta: "+lab.OtherEngine+". ":"")+(r.Holes>0?"Períodos sem captura: "+r.Holes+", "+r.HoleTime.TotalHours.ToString("0.0",CultureInfo.GetCultureInfo("pt-BR"))+" h. ":"")+(r.Rows.All(x=>x.Agent==null)?"As regras do agente só podem ser reproduzidas com a origem “"+LabReport.FromCaptures+"”. ":"")+SizeRules;
  }
  static object[] AgentCells(SizeWallet w){
   if(w==null)return new object[13];bool any=w.Bought>0;Func<double,object> when=v=>any?(object)v:null;return new object[]{w.Bought,w.Offered,w.Result.Closed,w.Result.Open,w.Result.Partials,when(w.Result.Pnl),when(w.Trace.Exposure),when(w.Trace.Together),when(w.Trace.Drawdown),when(w.Result.Drawdown),when(w.Blind*100),LabSizes.List(w.Barred),w.Issue??"Reproduzida"};
  }
  // Averages per operation. An empty field is a missing number, never zero.
  void WriteSizes(string path){
   var r=lab.Sizes;var s=new StringBuilder("origem,carteira,entrada_usd,oportunidades,sem_cotacao,incompletas,sem_compra,comparaveis,cobertura_pct,motivos_exclusao,motivos_sem_compra,arquivos_ilegiveis,arquivos_ausentes,capturas_replay_danificadas,periodos_sem_captura,horas_sem_captura,situacao,acertos,parciais,bruto_medio_usd,liquido_medio_usd,retorno_liquido_pct,empate_pct,pior_momento_usd,gas_usd,variavel_usd,impacto_usd,venda_bloqueada_usd,liquido_gas_2x_usd,liquido_desvio_2x_usd,liquido_ambos_2x_usd,simulado_gas_2x_usd,simulado_desvio_2x_usd,simulado_ambos_2x_usd,estimativa_compras,estimativa_exposicao_max_usd,estimativa_drawdown_usd,estimativa_drawdown_pct,estimativa_barrou,estimativa_prop_compras,estimativa_prop_exposicao_usd,estimativa_prop_drawdown_usd,estimativa_prop_drawdown_pct"+string.Concat(new[]{"agente","agente_prop"}.Select(p=>string.Concat("compras,ofertas,encerradas,abertas,parciais,resultado_usd,exposicao_max_usd,posicoes_juntas,drawdown_usd,drawdown_pct,capturas_sem_preco_pct,barrou,situacao".Split(',').Select(c=>","+p+"_"+c))))).AppendLine();
   foreach(var x in r.Rows){bool any=x.Trades>0;Func<double,object> when=v=>any?(object)v:null;
    s.AppendLine(string.Join(",",new object[]{lab.Source,lab.Book,x.Amount,r.Total,r.NoQuote,r.Unknown,r.NoEntry,x.Trades,r.Coverage,LabSizes.List(r.Reasons),LabSizes.List(r.Refusals),r.BadFiles,r.Absent,r.FramesLost,r.Holes,r.HoleTime.TotalHours,r.Issue??"Comparavel",when(x.Wins),when(x.Partials),x.Mean(x.Gross),x.Mean(x.Net),x.Percent(x.Net),x.BreakEven,when(x.Low),x.Mean(x.Gas),x.Mean(x.Variable),x.Mean(x.Impact),x.Mean(x.Blocked),x.Mean(x.GasTwice),x.Mean(x.SlipTwice),x.Mean(x.BothTwice),x.Mean(x.GasAgain),x.Mean(x.SlipAgain),x.Mean(x.BothAgain),x.Now.Taken,when(x.Now.Exposure),when(x.Now.Drawdown),when(x.Now.DrawdownPct),x.Now.Limit,x.Scaled.Taken,when(x.Scaled.Exposure),when(x.Scaled.Drawdown),when(x.Scaled.DrawdownPct)}.Concat(AgentCells(x.Agent)).Concat(AgentCells(x.AgentScaled)).Select(DiagnosticsLog.Cell)));}
   File.WriteAllText(path,s.ToString(),new UTF8Encoding(true));
  }
 }
}
