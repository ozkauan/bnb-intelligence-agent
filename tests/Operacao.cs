using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Records of a fictitious operation, written like the program writes them. Everything after Turn can be exchanged, to prove that the replay hides it.
 sealed class CaseLab {
  public static readonly DateTime T0=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);public const string Token="0x00000000000000000000000000000000000000aa",Pool="0x00000000000000000000000000000000000000bb",Other="0x00000000000000000000000000000000000000cc",Id="0123456789abcdef0123456789abcdef";
  public const string Config="V|profiles-v2|||C:1/2/3/4/5|M:1/2/3/4/5|A:1/2/3/4/5|5|0.8|0.06|1|45|30|20|3|5000|250|45|10|20|10|10|3|12|1";
  public readonly string Root;readonly Dictionary<string,StringBuilder> files=new Dictionary<string,StringBuilder>();public string Session="20260105-110000-abcdef01";
  public readonly Book Book=new Book{Cash=300};public TradeSheet Sheet;public double Qty,Price=1;public CostSheet In,Out;
  public CaseLab(string root){Root=root;}
  public static string S(double s){return T0.AddSeconds(s).ToString("o",CultureInfo.InvariantCulture);}
  public void Row(string kind,double at,string header,params object[] v){StringBuilder b;string key=Session+"|"+kind;if(!files.TryGetValue(key,out b)){files[key]=b=new StringBuilder("data_utc,sessao,"+header+"\r\n");}b.Append("\""+S(at)+"\",\""+Session+"\","+string.Join(",",v.Select(DiagnosticsLog.Cell))+"\r\n");}
  public void Save(){foreach(var f in files){string dir=Path.Combine(Root,f.Key.Split('|')[0]);Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,f.Key.Split('|')[1]+".csv"),f.Value.ToString(),new UTF8Encoding(true));}}
  public void Quote(double at,double price,double liq=50000,string flow="Monitor",double volume=20000,string pair=Pool){Row("quotes",at,"contexto,ca,par,dex,fonte,cotacao_utc,preco,mc,liquidez,vol5m,buy5m,sell5m,variacao5m,tipo_pool,identidade_valida",flow,Token,pair,"pancakeswap","DEX Screener",T0.AddSeconds(at),price,price*200000,liq,volume,50,10,12,"v2",true);}
  public void Watch(double at,double price,double liq=50000,string why=""){
   double sell=PaperMath.Sell(Qty*price,.06,.8,1,1,liq,false),net=(sell/5-1)*100;Row("position_monitor",at,"ca,par,token,entrada_utc,perfil,setup,prazo_min,preco_inicial,preco,liq_inicial,liq,vol5_inicial,vol5,top_inicial,top,bruto_pct,liquido_restante_pct,diferenca_pp,custo_restante_usd,saida_est_usd,resultado_total_pct,motivo",Token,Pool,"TST",T0,"Moderado","Momentum",60,1,price,50000,liq,20000,20000,20,20,(price-1)*100,net,0,5,sell,net,why);
  }
  public void Decide(double at,string why,bool passed){string ok=passed?"OK":"Volume baixo";Row("decisions",at,"perfil,ca,par,dex,token,config,modo,motivo_final,mercado,contrato,grafico,bsc,setup_custo,liq_gate,vol_gate,momentum_gate,score_gate,limite_diario,ja_operado,max_posicoes,saldo_insuficiente,preco,mc,liquidez,volume_5m,buys,sells,variacao5m,score,honeypot,mint,blacklist,buy_tax,sell_tax,top_efetivo,creator_pct,candles,estrutura,setup,setup_detalhe,cotacao_dupla,perfil_elegivel,idade_pool_min,limite_mc_min,limite_mc_max,limite_posicoes",
    PortfolioRules.Shared,Token,Pool,"pancakeswap","TST",Config,"auto",why,ok,"OK","OK","OK","OK","OK",ok,"OK","OK",false,false,false,false,1,200000,50000,passed?20000:100,50,10,12,70,0,0,0,1,1,20,1,30,"Alta","Momentum","Momentum OK","OK","Moderado",500,1000,900000,3);}
  // Purchase at T0, a fall to the stop at 60 s. Turn: what comes after it can be different.
  public CaseLab Story(double turn=double.MaxValue,int seed=0){
   var r=new Random(seed);Func<double,bool> on=t=>t<=turn;Func<double,double> p=v=>seed==0?v:v*(1.1+r.NextDouble());
   In=CostSheet.Buy(5,.06,.8,1,1,50000);Qty=In.Net/Price;double final=on(60)?.8:.5+r.NextDouble()*.2;double endAt=on(60)?60:75;Out=CostSheet.Sell(Qty*final,.06,.8,1,1,48000,false);
   for(double t=-3000;t<=4200;t+=30)Row("system_health",t,"evento",t==-3000?"Inicio":"Heartbeat");Decide(-300,"Nenhum perfil: Volume baixo",false);Decide(-10,"Observando: nova cotacao e atividade",true);
   Quote(-20,.98);Quote(-5,1);string exec="carteira,id_ordem,id_observacao_pai,evento,motivo,ca,par,dex,setup,config,planejado_utc,cotacao_inicial_utc,preco_planejado,preco_decisao,cotacao_decisao_utc,latencia_ms,desvio_pct";
   Row("execution",-10,exec,PortfolioRules.Shared,"o","","Observacao previa","Observando",Token,Pool,"pancakeswap","Momentum",Config,"","",.99,"","","","");Row("execution",-5,exec,PortfolioRules.Shared,"o","","Ordem em fila","fila",Token,Pool,"pancakeswap","Momentum",Config,"","",1,"","","","");Row("execution",.01,exec,PortfolioRules.Shared,"o","","Executada","Compra simulada executada",Token,Pool,"pancakeswap","Momentum",Config,"","",1,1,"",5000,0);
   string head="carteira,evento,ca,par,dex,preco,fracao,custo,recebido,pnl,posicao_total,motivo,fonte,cotacao_utc";Row("position_events",0,head,PortfolioRules.Shared,Ledger.Purchase,Token,Pool,"pancakeswap",1,"",5,"","","","Momentum","DEX Screener","");
   foreach(var x in new[]{new[]{5.0,1.05},new[]{10.0,1.2},new[]{15.0,1.1},new[]{20.0,1.1},new[]{45.0,1.02}}){double v=on(x[0])?x[1]:p(x[1]);Quote(x[0]-.5,v);Watch(x[0],v);}
   // The follow-up of the studies saw the fall first. The engine never uses it.
   if(on(57))Quote(57,.8,48000,"Acompanhamento / shadow");Quote(endAt-.8,final,48000);Watch(endAt-.1,final,48000,"Stop loss");Row("position_events",endAt,head,PortfolioRules.Shared,Ledger.Sale,Token,Pool,"pancakeswap",final,1,"",Out.Net,Out.Net-5,Out.Net-5,"Saida virtual: Stop loss","DEX Screener","");
   // Something that happened before the purchase and was only learned during the position, and another one learned after the end.
   string late="rede,ca,par,dex,indicador,estado,valor,texto,fonte,bloco,bloco_utc,conhecido_utc";Row("indicadores",30,late,"bsc",Token,Pool,"pancakeswap","lp_livre_pct","estimado",on(30)?91:37,"","BNB Chain",5,T0.AddMinutes(-40),T0.AddSeconds(30));Row("indicadores",2000,late,"bsc",Token,Pool,"pancakeswap","risco_rug","estimado","",seed==0?"alto":"baixo","estudo",9,T0.AddMinutes(-30),T0.AddSeconds(2000));
   Quote(400,p(.6),40000,"Acompanhamento / shadow");Quote(900,p(.9),41000,"Acompanhamento / shadow");Quote(1000,2,1,"Monitor",1,Other);Save();
   Book.History.Add(new Trade{Side=Ledger.Purchase,Address=Token,Symbol="TST",Pair=Pool,Time=T0.ToLocalTime(),Amount=5,FillPrice=1,PlannedPrice=1,DelayMs=5000,QuoteAgeMs=5000,PhotoAgeMs=5000,Costs=In,Strategy="Momentum",EntryProfile="Moderado",Engine="V",Thesis="Momentum",PositionId=Id,QuoteSource="DEX Screener"});
   Book.History.Add(new Trade{Side=Ledger.Sale,Address=Token,Symbol="TST",Pair=Pool,Time=T0.AddSeconds(endAt).ToLocalTime(),Amount=Out.Net,Pnl=Out.Net-5,OutcomePnl=Out.Net-5,FillPrice=final,Costs=Out,Strategy="Momentum",EntryProfile="Moderado",Engine="V",Thesis="Saida virtual: Stop loss",PositionId=Id,QuoteAgeMs=800,PhotoAgeMs=800});Book.Cash=300-5+Out.Net;
   Sheet=new TradeSheet{Id=Id,Wallet=PortfolioRules.Shared,Address=Token,Pair=Pool,Symbol="TST",Strategy="Momentum",Opened=T0,Closed=T0.AddSeconds(endAt),Amount=5,Proceeds=Out.Net,Net=Out.Net-5,NetPct=(Out.Net/5-1)*100,EntryPrice=1,ExitPrice=final,EntryCosts=In,ExitCosts=Out,EntryLiquidity=50000,SellTax=1,BestNet=on(10)?14:44,WorstNet=-30,BestGross=20,Readings=6,Build="0",
    Facts=new EntryFacts{Config=Config,MC=200000,Liquidity=50000,Volume=20000,Buys=50,Sells=10,Change=12,Age=500,Score=70,SellTax=1,BuyTax=1,WatchPrice=.99,PlanPrice=1,Path=new List<PathPoint>{new PathPoint{M=.1,P=5,N=1},new PathPoint{M=1.1,P=p(-28),N=-30}}}};
   foreach(int h in TradeSheet.Horizons)Sheet.After[h.ToString()]=h==30?new AfterPoint{Quality="Sem cotação na janela"}:new AfterPoint{Quality="Cotação do mesmo pool",Change=p(10),Held=p(-20),Liquidity=40000,Seen=Sheet.Closed.AddMinutes(h).AddSeconds(5)};Sheet.Complete=true;return this;
  }
  public CaseInput Input(){var x=new CaseInput{Wallet=PortfolioRules.Shared,Position=Ledger.Build(Book)[0],Sheet=Sheet};double cash=300;foreach(var t in Book.History){x.Before[t]=cash;cash+=t.Side==Ledger.Purchase?-t.Amount:t.Amount;}return x;}
  public OperationCase Read(){return CaseReader.Read(Input(),LogFileRef.In(Root));}
 }

 public partial class MainForm {
  static partial void CaseTests(Dictionary<string,Action> to,FakeNet net){
   to["p1 operacao leitura"]=CaseReading_;to["p1 operacao caixa"]=CaseMoney;to["p1 operacao replay"]=CaseReplay_;to["p1 operacao futuro oculto"]=CaseFuture;to["p1 operacao sem registro"]=CaseUnknown;to["p1 operacao retrospectiva"]=CaseOthers;
   to["p1 operacao exportar"]=CaseZip;to["p1 operacao arquivo"]=CaseKept;to["p1 operacao motor real"]=()=>CaseEngine(net);to["p1 operacao janela"]=CaseScreen;
  }
  static CaseLab Lab_(double turn=double.MaxValue,int seed=0){return new CaseLab(NewFolder()).Story(turn,seed);}
  static string Of_(List<CaseLine> l,string item){var x=l.FirstOrDefault(i=>i.Item==item);return x==null?null:x.Value;}

  static void CaseReading_(){
   var lab=Lab_();var c=lab.Read();
   Check(c.Done&&c.Logs&&c.Sessions.Count==1&&c.Id==CaseLab.Id&&c.MaxMinutes==60&&c.Config!=null&&c.Config.Stop==20&&c.Config.Dynamic,"operacao lida com o prazo e a configuracao dela");
   Check(c.Readings.Count==6&&c.Readings.All(r=>!r.Sparse)&&c.Readings.Last().Why=="Stop loss","leituras da posicao: "+c.Readings.Count);Check(c.Quotes.All(q=>q.Price!=2)&&c.Events.Any(e=>e.Title=="Outro pool do mesmo token"),"cotacao de outro pool nao vale");
   Check(c.Checks.Count>=15&&c.Checks.All(k=>k.Pass==true)&&c.Checks.Single(k=>k.Rule=="Volume em 5 min").Limit.Contains("250"),"regras da aprovacao com valor e limite: "+string.Join(", ",c.Checks.Where(k=>k.Pass!=true).Select(k=>k.Rule+" "+k.State)));Check(c.Checks.All(k=>k.Known<=c.Opened),"a avaliacao e anterior a compra");
   var entry=CaseAnalysis.Entry(c);Check(Of_(entry,"Preço de referência, na observação")==Fmt.Price(.99)&&Of_(entry,"Preço pago, com os custos").StartsWith(Fmt.Price(5/lab.Qty),StringComparison.Ordinal),"preco de referencia e preco simulado");Check(entry.All(l=>l.Value!="indisponível"||l.Nature==Basis.Missing),"o que falta e marcado");
   var m1=CaseAnalysis.React(c);Check(Near(m1.FromContent.Value,.8)&&Near(m1.FromReading.Value,15)&&Near(m1.Elsewhere.Value,2.2)&&!m1.Returned.HasValue,"tempo de reacao: "+m1.FromContent+" "+m1.FromReading+" "+m1.Elsewhere);
   Check(m1.Gaps==1&&Near(m1.LongestGap.Value,25)&&m1.Limit==-20&&m1.Beyond>0&&Near(m1.Beyond.Value,-20-c.Readings.Last().Rest.Value),"intervalo sem preco e distancia do stop");
   Check(c.Events.All(e=>e.Known>=e.At&&e.Ref!=null||e.Kind=="lacuna"),"cada fato tem origem, e ninguem soube antes de acontecer: "+string.Join(";",c.Events.Where(e=>e.Ref==null||e.Known<e.At).Select(e=>e.Title)));
   string text=File.ReadAllLines(Path.Combine(lab.Root,lab.Session,"position_monitor.csv"))[int.Parse(c.Readings[1].Ref.Substring(c.Readings[1].Ref.LastIndexOf('L')+1))-1];Check(text.Contains(CaseLab.S(10)),"a referencia leva a linha certa");
   var g=CaseAnalysis.Causes(c);Check(g.Any(f=>f.Key=="gatilho"&&f.Nature==Basis.Fact)&&g.Any(f=>f.Key=="mercado"&&f.Nature==Basis.Missing)&&g.Where(f=>f.Nature==Basis.Hypothesis).All(f=>CaseAnalysis.Group(f.Nature)=="Hipótese"),"causa comprovada, hipotese e indisponivel separadas");
   // A content that comes back after another one was evaluated is not a slow program.
   var back=new CaseLab(NewFolder());back.Story();back.Quote(12,.8,48000);back.Save();var r2=CaseAnalysis.React(back.Read());Check(r2.Returned.HasValue&&Near(r2.Returned.Value,48)&&r2.FromContent<1,"copia antiga separada da demora: "+r2.Returned+" "+r2.FromContent);Check(CaseAnalysis.Causes(back.Read()).Any(f=>f.Key=="copia"&&f.Nature==Basis.Hypothesis),"copia antiga e hipotese");
   // Two sessions, a compressed file, and a program that was closed in the middle.
   var cut=Lab_();string dir=Path.Combine(cut.Root,cut.Session),quotes=Path.Combine(dir,"quotes.csv");using(var z=new GZipStream(File.Create(quotes+".gz"),CompressionMode.Compress)){var b=File.ReadAllBytes(quotes);z.Write(b,0,b.Length);}File.Delete(quotes);string junk=Path.Combine(cut.Root,"20260105-120030-abcdef02");Directory.CreateDirectory(junk);File.WriteAllText(Path.Combine(junk,"system_health.csv"),"data_utc,sessao,evento\r\n\""+CaseLab.S(30)+"\",\"x\",\"Inicio\"\r\n");
   File.WriteAllText(Path.Combine(dir,"exit_guard.csv.gz"),"isto nao e gzip");var broken=cut.Read();Check(broken.Quotes.Count==c.Quotes.Count&&broken.Sessions.Count==1&&broken.Silences.Any(s=>s.Why.Contains("fechado"))==false,"arquivo compactado lido igual");Check(broken.Missing.Any(q=>q.What.Contains("exit_guard")),"arquivo danificado e declarado, e a investigacao continua");
  }

  static void CaseMoney(){
   var lab=Lab_();var b=CaseAnalysis.Reconcile(lab.Read());Check(b.Verdict=="Reconciliado"&&Near(b.Net.Value,lab.Out.Net-5)&&Near(b.PriceEffect.Value,lab.Out.Gross-lab.In.Net)&&Near(b.PriceEffect.Value-b.Costs.Value,b.Net.Value),"resultado = efeito do preco menos custos: "+b.Why);
   Check(b.Lines.Any(l=>l.Item=="Quantidade"&&l.Value.Contains("0% dos"))&&b.Lines.Any(l=>l.Item=="Limite desta prova"),"quantidade confere, com o limite da prova escrito");
   Func<Action<CaseLab>,OperationBook> change=a=>{var x=Lab_();a(x);return CaseAnalysis.Reconcile(x.Read());};
   Check(change(x=>x.Book.History[1].OutcomePnl+=.02).Verdict=="Divergente","resultado que nao fecha com o caixa");Check(change(x=>x.Book.History[1].Amount+=.02).Verdict=="Divergente","caixa diferente do registro e dos custos");Check(change(x=>x.Book.History[0].FillPrice=1.1).Verdict=="Divergente","quantidade que nao fecha");
   Check(change(x=>x.Book.History[1].OutcomePnl+=.004).Verdict=="Reconciliado","arredondamento de menos de meio centavo");
   var half=change(x=>{x.Book.History[0].Costs=null;x.Sheet.EntryCosts=null;});Check(half.Verdict=="Reconciliado"&&half.Why.Contains("Falta")&&!half.Costs.HasValue&&!half.PriceEffect.HasValue,"sem o custo da compra o caixa fecha, e os custos ficam desconhecidos");
   var lost=change(x=>x.Book.History.RemoveAt(0));Check(lost.Verdict=="Inconclusivo"&&!lost.Net.HasValue,"sem a compra nao ha resultado");
   var c=lab.Read();c.BookIssue="Caixa difere do historico";Check(CaseAnalysis.Reconcile(c).Verdict=="Divergente","carteira divergente aparece na operacao");var open=lab.Read().Upto(CaseLab.T0.AddSeconds(20));Check(CaseAnalysis.Reconcile(open).Verdict=="Em aberto"&&!CaseAnalysis.Reconcile(open).Net.HasValue,"operacao aberta nao tem resultado");
  }

  static void CaseReplay_(){
   var c=Lab_().Read();var r=new CaseReplay(c);Check(!r.Hide&&r.View==c,"comeca com tudo a mostra");r.Hide=true;Check(r.Now==c.Opened&&r.View!=c&&!r.View.Done&&r.View.Cash.Count==1&&r.View.Sheet==null&&r.View.ExitReason==null&&r.View.Missing.Count==0,"ocultar volta para a compra, sem a venda");
   Check(r.Limit==c.Opened.AddMinutes(60),"o fim da barra e o prazo, conhecido na compra, e nao o fim real");r.To(c.Opened.AddSeconds(29));Check(!r.View.Events.Any(e=>e.Kind=="estudo"),"o dado atrasado ainda nao existia");
   r.To(c.Opened.AddSeconds(30));var late=r.View.Events.Single(e=>e.Kind=="estudo");Check(Near(late.Late,2430)&&late.At<c.Opened,"aparece quando o programa soube, com o atraso: "+late.Late);
   int steps=0;while(!r.View.Done&&steps++<200)r.Next();Check(r.View.Done&&r.Now==c.Closed&&r.View.Events.Any(e=>e.Kind=="venda")&&r.View.Sheet!=null&&r.View.Sheet.After.Count==0&&!r.View.Sheet.Complete,"no instante da venda, o que veio depois continua oculto");
   r.To(c.Closed.AddMinutes(16));Check(r.View.Sheet.After.Count==2&&!r.View.Events.Any(e=>e.Text.IndexOf("alto",StringComparison.OrdinalIgnoreCase)>=0),"cada horario depois da venda aparece na sua hora");r.To(c.Closed.AddDays(3));Check(r.Now==c.Closed.AddMinutes(CaseReader.Tail)&&r.View.Sheet.Complete&&r.View.Sheet.After.Count==4,"o fim do replay");
   r.To(DateTime.MinValue);Check(r.Now==r.Start&&r.View.Cash.Count==0&&r.View.Opened==DateTime.MinValue&&r.View.Config==null&&CaseAnalysis.Entry(r.View).Single().Nature==Basis.Missing,"antes da compra nao ha compra");Check(r.State().Contains("antes da compra"),"estado escrito");
   r.Back();Check(r.Now==r.Start,"nao passa do comeco");r.Hide=false;Check(r.View==c&&c.Events.Count>=9&&c.Sheet.After.Count==4,"mostrar de novo devolve a operacao inteira, sem alteracao");
   // The path that the record goes on receiving while the position is open.
   Check(c.Upto(c.Opened.AddSeconds(30)).Facts.Path.Count==1&&c.Facts.Path.Count==2,"a trajetoria da ficha tambem respeita a hora");
  }

  // The proof of the replay: two operations equal until an instant and different after it look the same until there, in everything that is shown.
  static void CaseFuture(){
   var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};Func<CaseReplay,string> all=r=>js.Serialize(r.View)+CaseDocument.Text(r.View,true)+string.Concat(CaseDocument.Files(r.View).Select(f=>f.Key+f.Value))+r.State()+r.Limit.Ticks+"|"+r.Start.Ticks+js.Serialize(CaseArchive.Row(r.View));
   foreach(double turn in new[]{-1.0,12,31,58}){
    int seen=0;var one=new CaseReplay(Lab_(turn).Read()){Hide=true};one.To(CaseLab.T0.AddSeconds(turn));
    for(int seed=1;seed<4;seed++){var two=new CaseReplay(Lab_(turn,seed).Read()){Hide=true};foreach(double at in new[]{-400,-10,0,4,11,30,turn}.Where(x=>x<=turn)){one.To(CaseLab.T0.AddSeconds(at));two.To(CaseLab.T0.AddSeconds(at));string a=all(one),b=all(two);int d=0;while(d<a.Length&&d<b.Length&&a[d]==b[d])d++;Check(a==b,"futuro diferente apareceu em "+at+" s, corte "+turn+": "+(d<a.Length?a.Substring(Math.Max(0,d-60),Math.Min(120,a.Length-Math.Max(0,d-60))):""));seen++;}
     one.Hide=two.Hide=false;Check(all(one)!=all(two),"com o futuro a mostra as duas sao diferentes");one.Hide=two.Hide=true;}
    Check(seen>=3,"instantes comparados");
   }
  }

  static void CaseUnknown(){
   var lab=Lab_();var c=CaseReader.Read(lab.Input(),new LogFileRef[0]);Check(!c.Logs&&c.Quotes.Count==0&&c.Readings.Count==2&&c.Readings.All(r=>r.Sparse)&&c.Checks.Count==0,"sem registros ficam a carteira e a ficha");
   Check(c.Missing.Any(q=>q.What.StartsWith("Linha do tempo",StringComparison.Ordinal))&&c.Missing.Any(q=>q.What.StartsWith("Avaliação das regras",StringComparison.Ordinal)),"o que falta e dito");Check(CaseAnalysis.Reconcile(c).Verdict=="Reconciliado","o caixa ainda pode ser conferido");
   var m=CaseAnalysis.React(c);Check(!m.FromContent.HasValue&&!m.LongestGap.HasValue&&!m.LongestSame.HasValue,"sem leitura o tempo e desconhecido, e nao zero");string proof;var all=CaseAnalysis.WhatIf(c,out proof);Check(proof.Contains("Falta")&&!all.Any(w=>w.Name.StartsWith("Stop",StringComparison.Ordinal)),"sem leituras nenhuma regra e refeita: "+proof);
   // Before build 501: only a symbol.
   var old=new Book();old.History.Add(new Trade{Side=Ledger.Purchase,Symbol="OLD",Amount=5,Time=CaseLab.T0.ToLocalTime()});old.History.Add(new Trade{Side=Ledger.Sale,Symbol="OLD",Amount=4,Pnl=-1,OutcomePnl=-1,Time=CaseLab.T0.AddMinutes(5).ToLocalTime()});var x=new CaseInput{Wallet=Manual_,Position=Ledger.Build(old)[0]};c=CaseReader.Read(x,LogFileRef.In(lab.Root));
   Check(!c.Logs&&c.Missing.Any(q=>q.What.StartsWith("Contrato",StringComparison.Ordinal))&&CaseDocument.Text(c,true).Length>500&&CaseAnalysis.Reconcile(c).Verdict=="Reconciliado","operacao antiga abre com o que existe");foreach(var l in CaseDocument.Summary(c).Concat(CaseAnalysis.Entry(c)).Concat(CaseAnalysis.Position(c)).Concat(CaseAnalysis.Exit(c)))Check(!string.IsNullOrEmpty(l.Value),"linha sem texto: "+l.Item);
   Check(CaseConfig.Parse("qualquer coisa")==null&&CaseConfig.Parse(null)==null&&CaseConfig.Parse(CaseLab.Config.Replace("|20|","|x|"))==null,"configuracao de outro formato fica desconhecida");
   // The parts of fronts A and D: only what they wrote, and never a zero when they could not compare.
   lab=Lab_();lab.Row("posicao_sem_preco",50,"carteira,ca,par,inicio_utc,fim_utc,duracao_s,causa,variacao_pct,encerrada_antes",PortfolioRules.Shared,CaseLab.Token,CaseLab.Pool,CaseLab.T0.AddSeconds(35),CaseLab.T0.AddSeconds(45),10,"sem resposta",-7,false);
   string sim="id_posicao,carteira,ca,par,cenario,resultado_motor_usd,resultado_simulado_usd,taxas_usd,confere_com_a_carteira,motivo_ausencia";lab.Row("execucao_simulada",90,sim,CaseLab.Id,PortfolioRules.Shared,CaseLab.Token,CaseLab.Pool,"base",-1.5,-1.7,-.2,true,"");lab.Row("execucao_simulada",91,sim,"outra",PortfolioRules.Shared,CaseLab.Token,CaseLab.Pool,"base",1,1,1,true,"");lab.Row("execucao_simulada",92,sim,CaseLab.Id,PortfolioRules.Shared,CaseLab.Token,CaseLab.Pool,"cheio","","","","","sem reservas");lab.Save();c=lab.Read();
   Check(c.Caused&&c.Events.Single(e=>e.Title=="Sem preço confiável").Known==CaseLab.T0.AddSeconds(50)&&c.Simulated.Count==2&&c.Simulated[0].Text.Contains("-$0.20")&&c.Simulated[1].Nature==Basis.Missing&&c.Simulated[1].Text.Contains("sem reservas"),"registros das frentes A e D");Check(c.Upto(CaseLab.T0.AddSeconds(80)).Simulated.Count==0,"o simulador so aparece quando terminou");
  }

  static void CaseOthers(){
   var lab=Lab_();var c=lab.Read();string proof;var all=CaseAnalysis.WhatIf(c,out proof);Func<string,CaseWhatIf> of=n=>all.Single(w=>w.Name==n);double real=lab.Out.Net-5;
   Check(of("Como foi").Nature==Basis.Fact&&Near(of("Como foi").Usd.Value,real)&&Math.Abs(of("As mesmas regras, refeitas").Usd.Value-real)<.005&&of("As mesmas regras, refeitas").Exit=="Stop loss","as mesmas regras chegam a mesma saida: "+proof);
   Check(Near(of("Sem nenhum custo").Usd.Value,lab.Out.Gross-lab.In.Net),"sem custos");Check(of("Mantida mais 5 min").Usd.HasValue&&!of("Mantida mais 30 min").Usd.HasValue&&of("Mantida mais 30 min").Nature==Basis.Missing,"horario sem cotacao fica desconhecido");
   var loose=of("Stop de 30%");Check(loose.Usd.HasValue&&loose.Minutes>6&&loose.Note.Contains("depois da venda"),"um stop mais largo so usa precos de depois da venda, e diz isso: "+loose.Note);Check(all.Skip(1).All(w=>w.Nature!=Basis.Fact),"so o que aconteceu e comprovado");
   Check(CaseAnalysis.WhatIf(c.Upto(c.Closed.AddMinutes(1)),out proof).Count==0&&proof.Contains("futuro à mostra"),"com o futuro oculto nao ha comparacao");
   // A sale that the rules do not explain: nothing is compared with other rules.
   var odd=Lab_();odd.Book.History[1].Thesis="Saida manual";odd.Book.History[1].Time=CaseLab.T0.AddSeconds(16).ToLocalTime();var manual=odd.Read();all=CaseAnalysis.WhatIf(manual,out proof);Check(!all.Any(w=>w.Name.StartsWith("Stop de",StringComparison.Ordinal))&&proof.Contains("não chega"),"venda manual nao calibra: "+proof);
   // Isolation: nothing that decides, trains or feeds the Shadow names these classes, and the record has no field of them.
   string src=Path.Combine(Environment.CurrentDirectory,"src");if(Directory.Exists(src))foreach(var f in Directory.GetFiles(src,"*.cs")){string n=Path.GetFileName(f);if(n.StartsWith("19",StringComparison.Ordinal))continue;Check(!Regex.IsMatch(File.ReadAllText(f),@"\b(CaseAnalysis|CaseWhatIf|WhatIf|CaseReader|CaseArchive|CaseReplay|OperationCase)\b"),"arquivo que conhece a investigacao: "+n);}
   Check(!Regex.IsMatch(CaseArchive.Header,"stop_de|alvo|mantida|refeit|melhor"),"o registro continuo nao leva a retrospectiva");string kept=CaseDocument.Text(c,false);Check(!kept.Contains("E SE")&&CaseDocument.Text(c,true).Contains(CaseAnalysis.Warning),"o arquivo guardado nao leva a retrospectiva, e o individual leva o aviso");
  }

  static void CaseZip(){
   string dir=NewFolder();Directory.CreateDirectory(dir);var lab=Lab_();lab.Book.History[0].Strategy=lab.Book.History[1].Strategy=null;lab.Book.History[0].Thesis="minha tese particular";lab.Sheet.Strategy=null;lab.Sheet.BuyReason="minha tese particular";var c=lab.Read();
   Func<OperationCase,Dictionary<string,string>> zip=x=>{string path=Path.Combine(dir,Guid.NewGuid().ToString("N")+".zip");var check=WriteCase(x,path);Check(check.Problems.Count==0,"exportacao sem problemas: "+string.Join("; ",check.Problems));var d=new Dictionary<string,string>();DiagnosticZip.Each(path,(name,size,open)=>{using(var r=new StreamReader(open(),Encoding.UTF8))d[name]=r.ReadToEnd();});return d;};
   var full=zip(c);foreach(var n in new[]{"investigacao.txt","investigacao.json","linha_do_tempo.csv","leituras.csv","cotacoes.csv","integridade.txt"})Check(full.ContainsKey(n),"falta "+n);Check(full.Values.All(v=>v.IndexOf("tese particular",StringComparison.OrdinalIgnoreCase)<0),"o texto da compra manual nao sai do computador");
   var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Deserialize<Dictionary<string,object>>(full["investigacao.json"]);Check((string)json["Id"]==CaseLab.Id&&json.ContainsKey("Retrospectiva")&&CsvFile.Rows(new StringReader(full["leituras.csv"])).Count()==7,"dados completos");
   var part=zip(c.Upto(CaseLab.T0.AddSeconds(20)));Check(part["investigacao.txt"].Contains("FUTURO OCULTO")&&part["cotacoes.csv"].Split('\n').Length<full["cotacoes.csv"].Split('\n').Length&&part.Values.All(v=>!v.Contains("Stop loss")),"com o futuro oculto o arquivo tambem nao o tem");Directory.Delete(dir,true);
  }

  static void CaseKept(){
   string dir=NewFolder();var c=Lab_().Read();var a=new CaseArchive(dir);var row=a.Keep(c);Check(row!=null&&a.Has(c.Id)&&a.Rows.Length==1&&row.Verdict=="Reconciliado"&&row.Rule=="Stop loss"&&Near(row.Reaction.Value,.8),"guardada uma vez");
   var again=new CaseArchive(dir);var back=again.Open(c.Id);Check(again.Rows.Length==1&&again.Size==a.Size&&CaseDocument.Text(back,true)==CaseDocument.Text(c,true),"reabre igual, sem os registros");
   File.AppendAllText(Path.Combine(dir,"indice.ndjson"),"{\"Id\":\n");Check(new CaseArchive(dir).Damaged==1&&new CaseArchive(dir).Rows.Length==1,"linha cortada nao perde as outras");File.WriteAllText(Directory.GetFiles(Path.Combine(dir,"casos"))[0],"estragado");Check(again.Open(c.Id)==null,"arquivo danificado nao vira operacao");
   string to=NewFolder();again.Export(to,30);Check(CsvFile.Rows(new StringReader(File.ReadAllText(Path.Combine(to,"investigacoes.csv")))).Count()==2&&Directory.GetFiles(to,"*.txt").Length==1,"exportacao continua");Check(CaseSummary(again.Rows,true,null).Contains("reconciliado 1"),"resumo");
   Check(CaseSummary(new CaseRow[0],false,null).Contains("desligada"),"resumo sem dados");
  }
 }
}
