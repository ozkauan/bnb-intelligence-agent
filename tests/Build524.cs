// Testes da build 524: contas do portfolio, periodos, calendario e historico de patrimonio. Todas as operacoes daqui sao ficticias.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,Action> Build524(FakeNet net){return new Dictionary<string,Action>{{"524 posicoes reconstruidas",Ledger524},{"524 contas do periodo",Stats524},{"524 carteira real do motor",()=>Engine524(net)},{"524 historico de patrimonio",Equity524},{"524 calendario e datas",Calendar524},{"524 telas do portfolio",Screens524},{"524 historico longo",Speed524}};}
  static Trade Buy524(string ca,double amount,DateTime at,string engine="V7.3",string setup="Momentum"){return new Trade{Side=Ledger.Purchase,Address=ca,Symbol="T"+ca.Substring(ca.Length-3),Amount=amount,Time=at.ToLocalTime(),Engine=engine,Strategy=setup,EntryProfile="Moderado",Thesis="teste"};}
  static Trade Sell524(string ca,double amount,double pnl,double? outcome,DateTime at,string why="Saida virtual: Stop loss",string engine="V7.3",string setup="Momentum"){return new Trade{Side=Ledger.Sale,Address=ca,Symbol="T"+ca.Substring(ca.Length-3),Amount=amount,Pnl=pnl,OutcomePnl=outcome,Time=at.ToLocalTime(),Engine=engine,Strategy=setup,EntryProfile="Moderado",Thesis=why};}
  static bool Near(double? a,double b){return a.HasValue&&Math.Abs(a.Value-b)<1e-9;}

  static void Ledger524(){
   var at=new DateTime(2026,12,20,12,0,0,DateTimeKind.Utc);string a=Hash(1),b=Hash(2),c=Hash(3),d=Hash(4);var book=new Book();
   // Two purchases, two partial sales and the final one: one position, and the sum of its parts.
   book.History.Add(Buy524(a,5,at));book.History.Add(Buy524(a.ToUpperInvariant(),3,at.AddMinutes(1)));book.History.Add(Sell524(a,4,1,null,at.AddMinutes(5)));book.History.Add(Sell524(a,2,-.5,null,at.AddMinutes(6)));book.History.Add(Sell524(a,3.25,.75,1.25,at.AddMinutes(9)));
   // Bought again after closing: another position.
   book.History.Add(Buy524(a,5,at.AddMinutes(20)));book.History.Add(Sell524(a,4,-1,-1,at.AddMinutes(30)));
   book.History.Add(Sell524(b,7,2,2,at.AddMinutes(31)));           // sale without the purchase
   book.History.Add(Buy524(c,5,at.AddMinutes(32)));                 // open
   book.History.Add(Buy524(d,5,at.AddMinutes(33)));book.History.Add(Sell524(d,2,-.5,null,at.AddMinutes(34))); // neither open nor closed
   book.Positions.Add(new Position{Address=c,Symbol="C",Cost=5,Qty=1,Created=at.AddMinutes(32)});
   var all=Ledger.Build(book);Check(all.Count==5,"cinco posicoes, foram "+all.Count);var p=all[0];
   Check(p.Buys==2&&p.Sells==3&&Near(p.Bought,8)&&Near(p.Sold,9.25)&&Near(p.Net,1.25)&&Near(p.Realized,1.25)&&p.Issue==null,"varias compras e vendas parciais formam uma posicao");Check(Near(p.Percent,1.25/8*100)&&Near(p.Minutes,9),"retorno sobre o total comprado e duracao");
   Check(Near(all[1].Net,-1)&&Near(all[1].Bought,5),"recompra depois de encerrar e outra posicao");
   Check(all[2].NoEntry&&Near(all[2].Net,2)&&!all[2].Percent.HasValue&&!all[2].Minutes.HasValue&&all[2].Issue!=null,"venda sem compra: resultado registrado, retorno desconhecido");
   Check(all[3].Open&&!all[3].Net.HasValue&&all[3].Issue==null,"posicao aberta nao tem resultado final");Check(all[4].Unfinished&&!all[4].Net.HasValue&&all[4].Issue!=null,"sem encerramento o resultado e desconhecido, nao zero");
   Check(all.Sum(x=>x.Trades.Count)==book.History.Count,"nenhuma operacao fica fora nem aparece duas vezes");Check(all.All(x=>!x.Costs.HasValue),"custo sem registro nunca vira zero");
   // A result that does not match the trades is shown, not hidden.
   var wrong=new Book();wrong.History.Add(Buy524(a,5,at));wrong.History.Add(Sell524(a,6,1,3,at.AddMinutes(1)));Check(Ledger.Build(wrong)[0].Issue!=null,"divergencia entre registro e operacoes e sinalizada");
   // Trades from before build 501 have no contract.
   var old=new Book();old.History.Add(new Trade{Side=Ledger.Purchase,Symbol="VELHO",Amount=5,Time=at});old.History.Add(new Trade{Side=Ledger.Sale,Symbol="VELHO",Amount=6,Time=at.AddMinutes(3)});var legacy=Ledger.Build(old);Check(legacy.Count==1&&legacy[0].Unfinished&&legacy[0].UnknownSales==1,"livro antigo sem contrato abre sem inventar resultado");
   // With the number of build 522, two positions of the same contract at the same time stay apart, and the narrative of the purchase is kept.
   var twin=new Book();foreach(var id in new[]{"p1","p2"}){var x=Buy524(a,5,at);x.PositionId=id;x.EntryNarrative=id=="p1"?"IA":null;twin.History.Add(x);}var y=Sell524(a,6,1,1,at.AddMinutes(2));y.PositionId="p2";twin.History.Add(y);twin.Positions.Add(new Position{Address=a,PositionId="p1",Cost=5,Qty=1});var two=Ledger.Build(twin);
   Check(two.Count==2&&two[0].Open&&two[0].Narrative=="IA"&&!two[1].Open&&Near(two[1].Net,1),"numero da posicao separa compras do mesmo contrato");
   Check(Ledger.Build(new Book()).Count==0,"carteira vazia");
   Check(ExitGroup("Saida virtual: Stop loss (ultimo imposto conhecido)")==ExitGroup("Saida virtual: Stop loss")&&ExitGroup(null)=="Sem registro","motivo agrupado sem o detalhe");
  }

  static void Stats524(){
   var at=new DateTime(2026,12,1,12,0,0,DateTimeKind.Utc);var book=new Book();double[] results={2,-1,3,-2,-2,0,1};for(int i=0;i<results.Length;i++){string ca=Hash(100+i);book.History.Add(Buy524(ca,10,at.AddDays(i)));book.History.Add(Sell524(ca,10+results[i],results[i],results[i],at.AddDays(i).AddHours(1),"Saida virtual: Stop loss",i<3?"V7.2":"V7.3"));}
   var all=Ledger.Build(book);var r=BookStats.Of(all,Period.All);
   Check(r.Closed==7&&r.Wins==3&&r.Losses==3&&r.Even==1&&Near(r.WinRate,300.0/7),"acertos: empate nao e acerto nem perda");Check(Near(r.Factor,6.0/5)&&Near(r.Expectancy,1.0/7)&&Near(r.ReturnPct,1.0/70*100),"profit factor, expectativa e retorno");
   // The formula written in the tip gives the same number.
   Check(Near(r.Wins/7.0*r.AverageGain+r.Losses/7.0*r.AverageLoss,r.Expectancy.Value),"expectativa pelas duas formulas");Check(Near(r.FallUsd,4)&&Near(r.Best,3)&&Near(r.Worst,-2),"queda do acumulado, melhor e pior");Check(Near(r.Bought,70)&&Near(r.Sold,71)&&r.Trades==14&&Near(r.Realized,1),"totais comprado e vendido");
   Check(r.Few&&r.Engines==2,"amostra pequena e mistura de versoes sao sinalizadas");
   var part=BookStats.Of(all,new Period(at.AddDays(2),at.AddDays(4)));Check(part.Closed==2&&Near(part.NetClosed,1)&&part.Buys==2,"so o periodo pedido");var empty=BookStats.Of(all,new Period(at.AddDays(50),at.AddDays(60)));Check(empty.Closed==0&&!empty.WinRate.HasValue&&!empty.Expectancy.HasValue&&!empty.FallUsd.HasValue&&empty.FactorText==Fmt.None,"periodo vazio e ND, nao zero");
   var good=BookStats.Of(all.Take(1),Period.All);Check(!good.Factor.HasValue&&good.FactorText=="Sem perdas","sem perdas nao vira infinito");
   // A partial sale counts in the day it happened; the position counts when it closes.
   string z=Hash(900);var split=new Book();split.History.Add(Buy524(z,10,at));split.History.Add(Sell524(z,8,3,null,at.AddHours(1)));split.History.Add(Sell524(z,4,-1,2,at.AddDays(3)));var first=BookStats.Of(Ledger.Build(split),new Period(at,at.AddDays(1)));Check(first.Closed==0&&Near(first.Realized,3)&&first.Sells==1,"venda parcial entra no PnL do dia sem contar como encerrada");
   split.History.RemoveAt(2);split.Positions.Add(new Position{Address=z,Cost=5,Qty=1});var half=BookStats.Of(Ledger.Build(split),Period.All);Check(half.Closed==0&&half.Unknown==0&&Near(half.Realized,3),"posicao aberta com venda parcial nao e encerrada nem desconhecida");split.Positions.Clear();split.History.Add(Sell524(z,4,-1,2,at.AddDays(3)));
   Check(Near(BookStats.Of(Ledger.Build(split),Period.All).NetClosed,2),"parcial nao e contada duas vezes");int[] ranges={101,100,30,29,0,-20,-21};Check(string.Join("",ranges.Select(x=>PerformancePanel.Range(x)))=="0112334","faixas de retorno");
  }

  // Positions opened and closed by the program's own orders must give the same numbers as the wallet.
  static void Engine524(FakeNet net){
   using(var f=Open(NewFolder())){
    f.book=f.books[W];double before=f.book.Cash;int n=0;
    foreach(double exit in new[]{1.5,.7,1.1}){
     string ca="0x"+new string((char)('1'+n++),40);var t=Safe(Quote(PoolA,1));t.Address=t.Permission.Address=ca;f.tokens[ca]=t;f.TrackQuotes(new[]{t});Check(f.BuyCore(t,5,"teste",null,"Momentum"),"compra do motor");var p=f.book.Positions[0];
     var up=Safe(Quote(PoolA,exit));up.Address=ca;up.Seen=DateTime.UtcNow;f.tokens[ca]=up;f.TrackQuotes(new[]{up});if(exit>1)f.SellCore(p,up,.5,"Saida virtual: take profit parcial",true);f.SellCore(p,up,1,"Saida virtual: teste",true);Check(f.book.Positions.Count==0,"venda do motor");
    }
    var all=Ledger.Build(f.book);Check(all.Count==3&&all.All(p=>p.Issue==null&&p.Done),"posicoes do motor sem divergencia");Check(Math.Abs(all.Sum(p=>p.Net.Value)-(f.book.Cash-before))<1e-9,"soma dos resultados igual a variacao do caixa");
    Check(all.All(p=>p.Costs>0),"custos registrados pelo motor");foreach(var p in all)Check(Math.Abs(p.Trades.Where(t=>t.Costs!=null).Sum(t=>t.Costs.Net*(t.Side==Ledger.Sale?1:0))-p.Sold)<1e-9,"valor vendido e o liquido da folha de custos");
    string file=Path.Combine(f.folder,"posicoes.csv");f.WritePositions(file);var lines=File.ReadAllLines(file);Check(lines.Length==4&&lines.All(l=>l.Split(',').Length==lines[0].Split(',').Length),"CSV com uma linha por posicao");f.closing=true;
   }
  }

  static void Equity524(){
   var now=new DateTime(2026,12,20,12,0,0,DateTimeKind.Utc);var random=new Random(7);var points=new List<EquityPoint>();double v=300;for(int i=0;i<4000;i++){v=Math.Max(50,v+(random.NextDouble()-.5)*3);points.Add(new EquityPoint{Time=now.AddMinutes(-3*(4000-i)),Value=v});}
   // The exact drawdown survives the summary, whatever the size of the pieces delivered.
   var h=new EquityHistory();for(int i=0;i<points.Count;i+=37)h.Take("x",points.Take(i+37).Skip(Math.Max(0,i-500)).ToList(),now);double real=PaperMath.Drawdown(points.Select(p=>p.Value));var buckets=h.In("x",Period.All);
   Check(buckets.Sum(b=>b.N)==points.Count,"nenhum ponto perdido nem repetido");Check(Math.Abs(EquityHistory.Drawdown(buckets).Value-real)<1e-9,"drawdown igual ao calculado ponto a ponto");Check(buckets.Length<=201&&buckets.Last().Close==points.Last().Value,"um resumo por hora");
   var js=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue};var again=EquityHistory.Check(js.Deserialize<EquityHistory>(js.Serialize(h)));Check(Math.Abs(EquityHistory.Drawdown(again.In("x",Period.All)).Value-real)<1e-9&&!again.Take("x",points,now),"gravar, ler e repetir os mesmos pontos nao muda nada");
   // After 60 days the hours become days, and the fall is still exact.
   again.Take("x",new List<EquityPoint>{new EquityPoint{Time=now.AddDays(70),Value=points.Last().Value}},now.AddDays(70));var late=again.In("x",Period.All);Check(late.Length<20&&Math.Abs(EquityHistory.Drawdown(late).Value-real)<1e-9,"resumo diario mantem o drawdown, "+late.Length+" registros");EquityHistory.Check(again);
   Check(!EquityHistory.Drawdown(new EquityBucket[0]).HasValue,"sem valores e ND");bool refused=false;try{EquityHistory.Check(js.Deserialize<EquityHistory>("{\"Wallets\":{\"x\":[null]}}"));}catch{refused=true;}Check(refused,"arquivo invalido e recusado");
   // The program: the file survives a restart, and a broken one never blocks the wallets.
   string data=NewFolder();Directory.CreateDirectory(data);using(var f=Open(data)){f.books[W].Equity.AddRange(points.Skip(3000));f.book=f.books[W];f.SaveBook();f.KeepEquity();Check(File.Exists(f.EquityPath())&&!f.equityFault,"arquivo proprio gravado");f.closing=true;}
   using(var f=Open(data)){f.books[W].Equity.Clear();Check(f.EquityIn(W,Period.All).Sum(b=>b.N)==1000,"historico volta depois de reiniciar, mesmo sem os pontos da carteira");f.closing=true;}
   foreach(var x in Directory.GetFiles(data,"patrimonio-v1.json*"))File.WriteAllText(x,"{quebrado");using(var f=Open(data)){Check(f.EquityIn(W,Period.All).Sum(b=>b.N)==1000&&f.equityFault&&!f.storageFault,"arquivo ilegivel: usa os pontos recentes e nao bloqueia o motor");f.closing=true;}
   Check(Directory.GetFiles(data,"patrimonio-v1.json*").Any(x=>File.ReadAllText(x)=="{quebrado"),"o arquivo ilegivel nao e apagado");Directory.Delete(data,true);
  }

  static void Calendar524(){
   var p=Period.Parse("20/12/2026","21/12/2026");Check(p.HasValue&&p.Value.Has(new DateTime(2026,12,21,23,59,0,DateTimeKind.Local).ToUniversalTime())&&!p.Value.Has(new DateTime(2026,12,22,0,0,0,DateTimeKind.Local).ToUniversalTime()),"o ultimo dia entra inteiro");foreach(var bad in new[]{new[]{"21/12/2026","20/12/2026"},new[]{"","20/12/2026"},new[]{"31/02/2026","20/12/2026"},new[]{"abc","def"}})Check(!Period.Parse(bad[0],bad[1]).HasValue,"data invalida recusada: "+bad[0]);
   // A sale at 23:30 belongs to that local day, whatever the day in UTC.
   string a=Hash(1);var late=new DateTime(2026,12,20,23,30,0,DateTimeKind.Local);var b=new Book();b.History.Add(Buy524(a,5,late.AddHours(-1).ToUniversalTime()));b.History.Add(Sell524(a,3,.5,null,late.ToUniversalTime()));b.History.Add(Sell524(a,3,.5,1,late.AddHours(1).ToUniversalTime()));var days=ResultCalendar.Group(Ledger.Build(b));
   Check(days.Count==2&&Near(days[late.Date].Pnl,.5)&&days[late.Date].Closed==0&&days[late.Date.AddDays(1)].Closed==1,"dia local de cada venda");Check(Near(days.Values.Sum(d=>d.Pnl),1),"soma do calendario igual ao PnL");
  }

  static void Screens524(){
   using(var f=Window(1600,900,1,40)){
    f.Show();Split524(f.books[W]);f.ledgerBook=null;string key=f.ReplayKey(),state=State(f);Check(BookIssue(f.books[W],300)==null,"carteira de demonstracao valida: "+BookIssue(f.books[W],300));f.Go("Portfólio");
    for(int page=0;page<f.portfolioPages.Count;page++){f.portfolioPages.Index=page;for(int n=0;n<5;n++){f.PickPeriod(n);Application.DoEvents();}}
    f.PickPeriod(3);f.portfolioPages.Index=7;for(int i=0;i<Groups.Length;i++){f.groupBy.SelectedIndex=i;Check(f.groupGrid.RowCount>0,"agrupamento "+Groups[i]);if(i!=8)Check(f.groupGrid.Rows.Cast<DataGridViewRow>().Sum(r=>Convert.ToInt32(r.Cells[1].Value))==BookStats.Of(f.Positions(),Period.All).Closed,"grupos somam o total em "+Groups[i]);}
    f.setupView.SelectedItem="Momentum";Check(f.setupView.SelectedIndex>0&&f.Chosen().All(p=>p.Strategy=="Momentum"),"filtro de estrategia");f.portfolioPages.Index=6;Check(f.closedGrid.Rows.Count==f.Chosen().Count(p=>!p.Open),"lista de encerradas segue o filtro");f.setupView.SelectedIndex=0;
    f.periodFrom.Text="99/99/2026";f.ApplyPeriod();Check(f.ShownPeriod().From==Period.All.From,"data invalida nao muda o periodo");f.portfolioPages.Index=8;var day=f.calendar.Days.Keys.Max();f.calendar.Selected=day;f.RenderDay();Check(f.dayGrid.RowCount>0,"dia do calendario");f.PickDay(day);Check(Math.Abs(BookStats.Of(f.Positions(),f.ShownPeriod()).Realized-f.calendar.Days[day].Pnl)<1e-9,"o dia escolhido tem o mesmo PnL no desempenho");
    Check(f.ReplayKey()==key&&State(f)==state,"o portfolio nao muda parametros, carteiras nem operacoes");f.closing=true;
   }
  }
  // A long history must not make the screen slow. Printed for the review; the limit only catches a gross mistake.
  static void Speed524(){
   using(var f=Window(1600,900,1,40)){
    f.Show();var b=f.books[W];var at=DateTime.UtcNow.AddDays(-80);var r=new Random(3);for(int i=0;i<5000;i++){string ca=Hash(i+400000);double pnl=Math.Round((r.NextDouble()-.5)*2,2);b.History.Add(Buy524(ca,5,at.AddMinutes(i*20)));b.History.Add(Sell524(ca,5+pnl,pnl,pnl,at.AddMinutes(i*20+9)));}
    f.Go("Portfólio");foreach(int page in new[]{0,5,6,7}){f.portfolioPages.Index=page;var clock=System.Diagnostics.Stopwatch.StartNew();for(int i=0;i<10;i++)f.RenderBook();double ms=clock.Elapsed.TotalMilliseconds/10;Console.WriteLine("  5.000 posicoes, "+f.portfolioPages.Current+": "+ms.ToString("0.0",CultureInfo.InvariantCulture)+" ms por atualizacao");Check(ms<1000,"tela lenta: "+ms);}f.closing=true;
   }
  }
  // Some sales of the demonstration become a partial and a final sale, as the engine does.
  static void Split524(Book b){for(int i=b.History.Count-1;i>=0;i--){var s=b.History[i];if(s.Side!=Ledger.Sale||!(s.Pnl>0)||s.Costs!=null||i%3==0)continue;double half=Math.Round(s.Amount*.55,2),total=s.OutcomePnl.Value;var part=Sell524(s.Address,half,half-2.5,null,s.Time.ToUniversalTime().AddMinutes(-3),"Saida virtual: take profit parcial",s.Engine,s.Strategy);part.Symbol=s.Symbol;part.EntryProfile=s.EntryProfile;part.EntryMC=s.EntryMC;part.Pair=s.Pair;part.QuoteSource=s.QuoteSource;s.Amount-=half;s.Pnl=total-part.Pnl;s.Thesis="Saida virtual: Trailing stop";b.History.Insert(i,part);}}
  static void Captures524(Action<string,int,int,double,Action<MainForm>> one){
   Action<MainForm,int,Action> page=(f,n,more)=>{Split524(f.books[W]);f.ledgerBook=null;f.Go("Portfólio",n);if(more!=null)more();f.RenderBook();};
   foreach(var s in new[]{new{N="",W=1920,H=1080},new{N="-1366",W=1366,H=768}}){one("41-portfolio-524"+s.N,s.W,s.H,1,f=>page(f,0,null));one("42-encerradas"+s.N,s.W,s.H,1,f=>page(f,7,null));one("43-desempenho"+s.N,s.W,s.H,1,f=>page(f,8,null));one("44-calendario"+s.N,s.W,s.H,1,f=>page(f,9,()=>{f.calendar.Days=ResultCalendar.Group(f.Positions());var d=f.calendar.Days.Keys.Max();f.calendar.Month=d;f.calendar.Selected=d;}));}
   one("45-periodo-1366",1366,768,1,f=>page(f,8,()=>f.PickPeriod(4)));
  }
 }
}
