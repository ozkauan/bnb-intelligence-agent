// Testes da build 524: laboratorio de estrategias. Todos os precos e operacoes daqui sao ficticios.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,Action> Lab524(FakeNet net){return new Dictionary<string,Action>{{"524 lab igual ao replay",LabEngine524},{"524 lab revisao GMC",LabGmc524},{"524 lab revisao impostos",LabTaxes524},{"524 lab configuracoes",LabVariants524},{"524 lab entrada e dados",LabEntry524},{"524 lab cobertura social",LabCover524},{"524 lab estatistica",LabJudge524},{"524 lab arquivo de capturas",LabArchive524},{"524 lab tela",()=>LabScreen524(net)}};}
  static readonly DateTime Lab0=new DateTime(2026,12,1,12,0,0,DateTimeKind.Utc);
  static MarketSample Shot(string ca,DateTime at,double price,int n){return new MarketSample{Address=ca,Symbol="T"+ca.Substring(39),Pair="0x"+ca.Substring(2).ToLowerInvariant().Replace('0','f'),Dex="dex",Seen=at,Price=price,Liquidity=200000,Volume=1000,Buys=10+n%7,Sells=5+n%3,BuyTax=0,SellTax=0,Opportunity=80,Setup="Momentum",Profile="Moderado",MaxMinutes=30,Eligible=new List<string>{"Moderado"}};}
  static MarketFrame Cycle(DateTime at,bool tick,params MarketSample[] rows){return new MarketFrame{Time=at,Tick=tick,Schema=ReplayEngine.Schema,Key="k",Rows=rows.ToList()};}
  // Observation at 0 s, queue at 10 s, purchase at 20 s, then one price every 10 seconds.
  static List<MarketFrame> Track(params double[] prices){return new[]{1.0,1,1}.Concat(prices).Select((x,i)=>Cycle(Lab0.AddSeconds(10*i),i>0,Shot(Hash(7),Lab0.AddSeconds(10*i),x,i))).ToList();}
  static LabCase CaseOf(IEnumerable<MarketFrame> frames,bool ended=false){var a=frames.ToArray();var q=a[0].Rows[0];var c=new LabCase{Address=q.Address,Symbol=q.Symbol,Pair=q.Pair,Dex=q.Dex,Book="Moderado",Signal=a[0].Time,Minutes=q.MaxMinutes,Ended=ended};c.Path.AddRange(a.Select(f=>new LabQuote{Now=f.Time,Tick=f.Tick,Q=f.Rows[0]}));return c;}
  static LabOutcome Try(LabVariant v,params double[] prices){return LabRun.Of(CaseOf(Track(prices)),v,new ReplaySettings(),null);}
  static readonly LabVariant Same524=new LabVariant();
  static double[] Flat(double v,int n){return Enumerable.Repeat(v,n).ToArray();}

  // The reference must be the agent's own strategy. The replay engine, unchanged since 516, is the judge.
  static void LabEngine524(){
   int closed=0,none=0;var reasons=new HashSet<string>();
   for(int seed=0;seed<600;seed++){
    var dice=new Random(seed);double price=1;var list=new List<MarketFrame>();double drift=(dice.NextDouble()-.5)*.02;
    for(int i=0;i<230;i++){if(i>1)price*=1+drift+(dice.NextDouble()-.5)*.05;var at=Lab0.AddSeconds(10*i);var q=Shot(Hash(seed+1),at,price,i);if(seed%5==0&&i==60)q.Alert=true;if(seed%7==0&&i==40)q.Blocked=true;if(seed%11==0&&i>50)q.Liquidity=60000;if(seed%13==0&&i<12)q.Eligible.Clear();if(seed%6==0){q.SellTax=i<30?3:(double?)null;if(i>=30)q.Eligible.Clear();}if(seed%2==1&&i>0&&dice.Next(3)==0){var a=list[list.Count-1].Rows[0];q.Price=price=a.Price;q.Liquidity=a.Liquidity;q.Volume=a.Volume;q.Buys=a.Buys;q.Sells=a.Sells;}if(seed%9==2&&i<20&&dice.Next(2)==0)q.Seen=at.AddSeconds(-14);list.Add(Cycle(at,i%3!=0,q));}
    var s=new ReplaySettings{Dynamic=seed%4!=0,Tolerance=seed%3==0?1:5};var e=ReplayEngine.Run(list,"Moderado","teste",s);var c=CaseOf(list.SkipWhile(f=>f.Tick||f.Rows[0].Eligible.Count==0));var o=LabRun.Of(c,Same524,s,null);
    if(e.Closed==1){closed++;reasons.Add(e.Exits.Keys.First());Check(o.State==LabState.Closed&&Math.Abs(o.Net-e.Pnl)<1e-9&&e.Exits.ContainsKey(o.Why)&&o.Partial==(e.Partials==1),"caminho "+seed+": "+e.Pnl+" "+e.Exits.Keys.First()+" contra "+o.Net+" "+o.Why);}
    else if(e.Open==1)Check(o.State==LabState.Open&&o.Entry>Lab0,"caminho "+seed+": aberta no replay e, no laboratorio, "+o.State+" "+o.Why+" "+(o.Entry-Lab0).TotalSeconds);else{none++;Check(!o.Entry.Equals(DateTime.MinValue)==false,"caminho "+seed+": sem compra nos dois");}
   }
   Check(closed>400&&reasons.Count>=5,"caminhos variados: "+closed+" fechados, "+none+" sem compra, "+string.Join("; ",reasons));
   // Nothing ahead of the moment is used: cutting the future does not change what had already happened.
   var full=Track(1.1,1.35,1.5,1.7,1.6,1.4,1.2,1,1,1);var whole=LabRun.Of(CaseOf(full),Same524,new ReplaySettings(),null);
   for(int n=4;n<=full.Count;n++){var part=LabRun.Of(CaseOf(full.Take(n)),Same524,new ReplaySettings(),null);Check(full[n-1].Time>=whole.Exit?part.State==LabState.Closed&&part.Net==whole.Net&&part.Exit==whole.Exit:part.State==LabState.Open,"corte do futuro em "+n);}
  }

  // ChatGPT review of 2026-12-27, point 3. The numbers are the public market fields of the GMC case; address, pool and everything else are fictitious.
  static MarketSample Gmc(string hour,double price,double liquidity,double volume,double buys,double sells){
   var q=Shot(Hash(3),DateTime.Parse("2026-12-27T"+hour+"Z",CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal),price,0);q.Liquidity=liquidity;q.Volume=volume;q.Buys=buys;q.Sells=sells;return q;
  }
  static MarketSample GmcEntry(string hour){return Gmc(hour,.001096,87456.24,6946.11,53,33);}
  static MarketSample[] GmcWalk(){return new[]{Gmc("03:43:46.003",.001289,95003.84,6718.06,66,41),Gmc("03:44:06.862",.001836,114977.39,23077.62,61,50),Gmc("03:44:11.721",.001836,114977.39,23077.62,61,50),Gmc("03:44:15.351",.001289,95003.84,6718.06,66,41)};}
  static void LabGmc524(){
   // The observation comes before the queue of the case, with other content, so that the queue starts exactly at the first row of the table.
   Func<MarketSample[],List<MarketFrame>> frames=rows=>new[]{Gmc("03:23:40.000",.00109,87000,6900,50,33)}.Concat(rows).Select((q,i)=>Cycle(q.Seen,i>0,q)).ToList();var s=new ReplaySettings();
   Action<string,MarketSample[],bool> ask=(name,rows,buys)=>{
    var f=frames(rows);var e=ReplayEngine.Run(f,"Moderado","GMC",s);var o=LabRun.Of(CaseOf(f),Same524,s,null);Check((e.Filled==1)==buys,"replay, "+name+": "+e.Filled);Check((o.Entry!=DateTime.MinValue)==buys,"laboratorio, "+name+": "+o.State+" "+o.Why);
    // The live queue uses the same rule on the order made from the first row.
    var a=rows[0];var w=new PendingPaper{Address=a.Address,Pair=a.Pair,Dex=a.Dex,Time=a.Seen,QuoteSeen=a.Seen,Price=a.Price,Volume=a.Volume,Buys=a.Buys,Sells=a.Sells};var b=rows[rows.Length-1];Check(!WatchRules.SamePhoto(w,b.Price,b.Volume,b.Buys,b.Sells)==buys,"motor, "+name);};
   var queue=GmcEntry("03:23:55.223");var again=GmcEntry("03:24:00.258");ask("confirmacao identica espera",new[]{queue,again},false);
   var moved=GmcEntry("03:24:10.000");moved.Buys=54;ask("mesmo preco com atividade nova compra",new[]{queue,again,moved},true);
   var end=LabRun.Of(CaseOf(frames(Enumerable.Range(0,12).Select(i=>GmcEntry("03:"+(23+(55+5*i)/60)+":"+((55+5*i)%60).ToString("00")+".223")).ToArray()),true),Same524,s,null);Check(end.State==LabState.NoEntry&&end.Why.Contains("sem cotação nova"),"sem mudanca a ordem expira em 45 s e nao e falta de captura: "+end.State+" "+end.Why);
   // Every variant that goes through the queue obeys the same rule.
   foreach(var v in LabVariant.For(s).Where(v=>v.Shift<=0)){var f=frames(new[]{queue,again});if(v.Shift<0)f.RemoveAt(0);Check(LabRun.Of(CaseOf(f),v,s,null).Entry==DateTime.MinValue,"variacao "+v.Id+" tambem espera");}
   // A purchase that really happened in 521 is reproduced as recorded, whatever the queue would do today.
   var past=CaseOf(new[]{Cycle(queue.Seen,false,queue),Cycle(again.Seen,true,again)});past.Forced=true;past.Signal=again.Seen;Check(LabRun.Of(past,Same524,s,null).Entry==queue.Seen,"compra historica forcada continua separada");

   // Exit: the position is injected. The live ledger judges each answer in the order of arrival, scanner in a batch and monitor alone.
   var walk=GmcWalk();var used=Judged(walk);Check(string.Join(",",used.Select(q=>q.Seen.ToString("mm:ss",CultureInfo.InvariantCulture)))=="43:46,44:06,44:11","a repeticao do scanner depois de 29,35 s e recusada: "+used.Length);
   Func<MarketSample[],LabOutcome> hold=rows=>{var f=rows.Select(q=>Cycle(q.Seen,true,q)).ToList();f.Insert(0,Cycle(rows[0].Seen.AddSeconds(-5),true,GmcEntry(rows[0].Seen.AddSeconds(-5).ToString("HH:mm:ss.fff",CultureInfo.InvariantCulture))));var c=CaseOf(f);c.Forced=true;return LabRun.Of(c,Same524,s,null);};
   var kept=hold(used);Check(kept.State==LabState.Open&&kept.Partial,"venda parcial no pico e posicao aberta: "+kept.State+" "+kept.Why);Check(hold(walk).Why=="Trailing stop","sem a recusa a foto antiga venderia, como na 521");
   var crash=Gmc("03:44:15.351",.00121,92000,31000,70,95);var fell=Judged(walk.Take(3).Concat(new[]{crash}).ToArray());Check(fell.Length==4&&hold(fell).Why=="Trailing stop"&&hold(fell).Exit==crash.Seen,"queda rapida verdadeira vende na hora");
   // The Shadow row, 0.8 s later, never fills a sale that was decided before it.
   var late=hold(used.Concat(new[]{Gmc("03:44:16.119",.001442,100581.53,37983.11,98,118)}).ToArray());Check(late.State==LabState.Open||late.Exit>=DateTime.Parse("2026-12-27T03:44:16.119Z",CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal),"leitura posterior nao preenche venda anterior");
  }
  // What the engine would keep of these answers: rows with an even place in the case come from the scanner, the others from the monitor.
  static MarketSample[] Judged(MarketSample[] rows){
   var ledger=new QuoteLedger();return rows.Where((q,i)=>{var t=new Token{Address=q.Address,Pair=q.Pair,Dex=q.Dex,Price=q.Price,Liquidity=q.Liquidity,Volume=q.Volume,Buys=q.Buys,Sells=q.Sells,Seen=q.Seen,Asked=q.Seen.AddMilliseconds(-300),Route=i==0||i==3&&q.Price==rows[0].Price?"scanner":"monitor"};ledger.See(t);return !QuoteLedger.Refused(t);}).ToArray();
  }

  // Point 4: a missing tax is not a verified zero, in any variant and in any source.
  static void LabTaxes524(){
   var s=new ReplaySettings();Func<double?,double?,bool,LabVariant,LabOutcome> run=(buy,sell,forced,v)=>{var f=Track(1.1,1.6,1.2,.7);foreach(var x in f){x.Rows[0].BuyTax=buy;x.Rows[0].SellTax=sell;}var c=CaseOf(f);c.Forced=c.Free=forced;return LabRun.Of(c,v,s,null);};
   foreach(bool forced in new[]{true,false})foreach(var v in LabVariant.For(s).Where(v=>v.Story==0&&v.Shift==0)){
    string name=v.Id+(forced?", rejeitada do Shadow":", oportunidade");var no=run(null,2,forced,v);Check(no.State==LabState.NoData&&!no.Known&&no.Net==0&&no.Why.Contains("imposto"),"imposto de compra ausente e sem dados, "+name+": "+no.State+" "+no.Net);
    Check(run(2,null,forced,v).State==LabState.NoData,"imposto de venda ausente e sem dados, "+name);Check(run(0,0,forced,v).Entry!=DateTime.MinValue,"imposto verificado em zero entra, "+name);}
   Check(LabRun.Of(CaseOf(Track(1.1,1.6,1.2,.7)),Same524,s.Stress(),null).Known&&run(0,0,true,Same524).Net>run(3,0,true,Same524).Net,"zero verificado e imposto conhecido dao resultados diferentes");
  }

  static void LabVariants524(){
   var s=new ReplaySettings();var all=LabVariant.For(s);Check(all[0].Id=="original"&&all.Select(v=>v.Id).Distinct().Count()==all.Count&&all.Select(v=>v.Name).Distinct().Count()==all.Count&&all.Count==26,"original primeiro e nomes unicos");
   Check(new[]{"Stop loss","Take profit","Trailing stop","Venda parcial","Perda de momentum","Queda de volume","Entrada","Filtro econômico","Narrativa"}.All(g=>all.Count(v=>v.Group==g)>=2),"todos os grupos pedidos");
   Check(s.Stop==20&&all[1].Apply(s).Stop==10&&s.Stop==20,"a configuracao original nao e alterada");Func<string,LabVariant> v1=id=>all.Single(v=>v.Id==id);
   double cost=LabRun.RoundTrip(s,Shot(Hash(7),Lab0,1,0)).Value;Check(cost>4&&cost<8,"custo de ida e volta: "+cost);var none=Shot(Hash(7),Lab0,1,0);none.SellTax=null;Check(!LabRun.RoundTrip(s,none).HasValue,"imposto desconhecido nao vira zero");
   var dip=new[]{.9,.88,1.4,1.6};Check(Try(v1("stop-0.5"),dip).Why=="Stop loss"&&Try(Same524,dip).State==LabState.Open,"stop mais curto sai antes");Check(Try(v1("stop-1.5"),.77).State==LabState.Open&&Try(Same524,.77).Why=="Stop loss","stop mais largo aguenta");
   var up=new[]{1.25,1.25,1.25};Check(Try(v1("alvo-0.5"),up).Partial&&!Try(Same524,up).Partial,"alvo mais perto");
   var peak=new[]{1.5,1.7,1.5,1.45};Check(Try(v1("trailing-0.5"),peak).Why=="Trailing stop"&&Try(v1("trailing-2"),peak).State==LabState.Open,"trailing mais curto e mais largo");
   // Partial sales: the result moves in the expected order when the price falls after the target.
   var fall=new[]{1.5,1.2,1.0};double p0=Try(v1("parcial-0"),fall).Net,p25=Try(v1("parcial-25"),fall).Net,p50=Try(Same524,fall).Net,p75=Try(v1("parcial-75"),fall).Net,p100=Try(v1("parcial-100"),fall).Net;Check(p0<p25&&p25<p50&&p50<p75&&p75<p100,"quanto mais vende no alvo, melhor quando o preco cai: "+string.Join(" ",new[]{p0,p25,p50,p75,p100}.Select(x=>x.ToString("F2",CultureInfo.InvariantCulture))));
   Check(Try(v1("parcial-100"),fall).Why=="Take profit","venda total no alvo");var off=new ReplaySettings{Dynamic=false};Check(LabRun.Of(CaseOf(Track(fall)),v1("parcial-25"),off,null).Partial&&!off.Dynamic,"venda parcial tambem com a saida dinamica desligada");
   // Momentum: a fall with more sales than purchases. The same fall without this evidence, or without the numbers, is not an exit.
   var soft=Flat(1.0,12).Concat(new[]{.97,.93,.92,.92}).ToArray();Func<LabVariant,Action<MarketSample>,LabOutcome> with=(v,change)=>{var f=Track(soft);foreach(var x in f)change(x.Rows[0]);return LabRun.Of(CaseOf(f),v,s,null);};
   Check(with(v1("momentum-5"),q=>{q.Buys=5+(q.Seen.Second/10);q.Sells=30;}).Why=="Perda de momentum","momentum: queda com venda dominante");Check(with(v1("momentum-5"),q=>q.Buys=50+q.Seen.Second/10).State==LabState.Open,"momentum: compra dominante nao sai");
   var blank=Track(soft);foreach(var f in blank.Skip(3))f.Rows[0].Buys=f.Rows[0].Sells=null;Check(LabRun.Of(CaseOf(blank),v1("momentum-5"),s,null).State==LabState.Open,"momentum: sem dados nao sai");
   var thin=Track(Flat(1,25));foreach(var f in thin.Skip(20))f.Rows[0].Volume=400;Check(LabRun.Of(CaseOf(thin),v1("volume-50"),s,null).Why=="Queda de volume"&&LabRun.Of(CaseOf(thin),v1("volume-25"),s,null).State==LabState.Open,"volume: metade e um quarto");
   foreach(var f in thin.Skip(20))f.Rows[0].Volume=null;Check(LabRun.Of(CaseOf(thin),v1("volume-50"),s,null).State==LabState.Open,"volume desconhecido nao e queda");
   var one=Track(Flat(1,25));one[22].Rows[0].Volume=1;Check(LabRun.Of(CaseOf(one),v1("volume-50"),s,null).State==LabState.Open,"uma leitura isolada nao basta");
   // Economic filters.
   var dear=Track(1,1);foreach(var f in dear)f.Rows[0].BuyTax=f.Rows[0].SellTax=3;var no=LabRun.Of(CaseOf(dear),v1("custo-33"),s,null);Check(no.State==LabState.NoEntry&&no.Known&&no.Net==0&&no.Why.Contains("custo"),"custo alto nao entra e vale zero");Check(LabRun.Of(CaseOf(Track(1,1)),v1("custo-33"),s,null).State==LabState.Open,"custo normal entra");
   foreach(var f in dear)f.Rows[0].SellTax=null;Check(LabRun.Of(CaseOf(dear),v1("custo-33"),s,null).State==LabState.NoData,"imposto desconhecido nao e custo baixo");foreach(var f in dear){f.Rows[0].SellTax=0;f.Rows[0].Liquidity=99999;}Check(LabRun.Of(CaseOf(dear),v1("liquidez-100"),s,null).State==LabState.NoEntry,"liquidez minima");
   // Worse costs always give a worse result for the same exit.
   var stress=LabRun.Of(CaseOf(Track(.7)),Same524,s.Stress(),null);Check(stress.Net<Try(Same524,.7).Net,"custos piores");
  }

  static string SocialRow(DateTime at,string ca,string stage,string quality){return at.ToString("o",CultureInfo.InvariantCulture)+",s,"+at.ToString("o",CultureInfo.InvariantCulture)+","+ca+",v1,\"n,1\","+stage+","+quality+",x,True,a,1,2,False";}
  const string SocialHead="data_utc,sessao,conhecido_utc,ca,versao,narrativa,estagio,qualidade,evidencia,contrato_citado,papel,autores_15m,autores_60m,lacuna";
  const string CoverHead="data_utc,sessao,avaliado_utc,versao,estado,coberto_desde_utc,fonte_ate_utc,motivo";
  static string CoverRow(DateTime at,string state,string session="s"){return at.ToString("o",CultureInfo.InvariantCulture)+","+session+","+at.AddSeconds(-1).ToString("o",CultureInfo.InvariantCulture)+",v1,"+state+",,,";}
  static void Beats(StoryLog log,DateTime from,DateTime to,string session="s"){var b=new StringBuilder(CoverHead+"\n");for(var t=from;t<=to;t=t.AddSeconds(30))b.Append(CoverRow(t,StoryLog.Covered,session)+"\n");log.Read(new StringReader(b.ToString()));}
  // Point 6 of the review, on the side of the reader. The joint test with the real producer lives with the producer.
  static void LabCover524(){
   string a=Hash(7),b=Hash(8);Func<string,string[],TextReader> file=(head,rows)=>new StringReader(head+"\n"+string.Join("\n",rows));Func<string,string,DateTime,string> tok=(ca,stage,at)=>SocialRow(at,ca,stage,"Mista");
   var log=new StoryLog();log.Read(file(SocialHead,new[]{tok(a,"Acelerando",Lab0),tok(b,"Sem vinculo",Lab0)}));Check(log.At(a,Lab0.AddSeconds(5))==Story.Unknown,"sem arquivo de cobertura nada e conhecido");
   Beats(log,Lab0,Lab0.AddHours(2));Check(log.At(a,Lab0.AddMinutes(119))==Story.Weak&&log.At(b,Lab0.AddMinutes(119))==Story.None,"vinculo estavel por duas horas continua valido");Check(log.At(Hash(9),Lab0.AddHours(1))==Story.Unknown,"token sem registro nao e token sem narrativa");
   Check(log.At(a,Lab0.AddHours(2).AddSeconds(90))==Story.Weak&&log.At(a,Lab0.AddHours(2).AddSeconds(91))==Story.Unknown,"sessao interrompida vale por 90 s, nao por uma hora");
   log.Read(file(SocialHead,new[]{tok(b,"Emergente",Lab0.AddMinutes(100))}));Check(log.At(a,Lab0.AddMinutes(110))==Story.Weak&&log.At(b,Lab0.AddMinutes(99))==Story.None&&log.At(b,Lab0.AddMinutes(100))==Story.Weak,"mudancas em momentos distintos nao se misturam");
   // The source drops for 10 minutes, and the text tells the reason. Then the coverage returns.
   var cut=new StoryLog();cut.Read(file(SocialHead,new[]{tok(a,"Acelerando",Lab0)}));Beats(cut,Lab0,Lab0.AddMinutes(10));cut.Read(file(CoverHead,new[]{CoverRow(Lab0.AddMinutes(10).AddSeconds(3),"Sem cobertura")}));Beats(cut,Lab0.AddMinutes(20),Lab0.AddMinutes(30));
   Check(cut.At(a,Lab0.AddMinutes(10).AddSeconds(2))==Story.Weak&&cut.At(a,Lab0.AddMinutes(10).AddSeconds(3))==Story.Unknown&&cut.At(a,Lab0.AddMinutes(19))==Story.Unknown&&cut.At(a,Lab0.AddMinutes(21))==Story.Weak,"desconexao vale na hora em que foi registrada");
   // Restart: the new session does not inherit lines from the old one, even in the same folder.
   var next=new StoryLog();next.Read(file(SocialHead,new[]{tok(a,"Acelerando",Lab0)}));Beats(next,Lab0,Lab0.AddMinutes(5));Beats(next,Lab0.AddMinutes(6),Lab0.AddMinutes(20),"outra");Check(next.At(a,Lab0.AddMinutes(4))==Story.Weak&&next.At(a,Lab0.AddMinutes(10))==Story.Unknown,"reinicio nao herda a sessao anterior");
   // The evaluation started at 12:00:00 and was written 40 s later: the agent did not have it before that.
   var slow=new StoryLog();Beats(slow,Lab0.AddMinutes(-5),Lab0.AddMinutes(5));slow.Read(file(SocialHead,new[]{Lab0.AddSeconds(40).ToString("o",CultureInfo.InvariantCulture)+SocialRow(Lab0,a,"Acelerando","Mista").Substring(Lab0.ToString("o",CultureInfo.InvariantCulture).Length)}));Check(slow.At(a,Lab0.AddSeconds(39))==Story.Unknown&&slow.At(a,Lab0.AddSeconds(40))==Story.Weak,"vale a hora da gravacao, nao a da avaliacao");
   var hole=new StoryLog();Beats(hole,Lab0,Lab0.AddMinutes(5));hole.Read(file(SocialHead,new[]{tok(a,"Acelerando",Lab0).Replace(",False",",True"),tok(b,"Fora da avaliacao",Lab0)}));Check(hole.At(a,Lab0.AddMinutes(1))==Story.Unknown&&hole.At(b,Lab0.AddMinutes(1))==Story.Unknown,"lacuna e token fora da avaliacao sao desconhecidos");
   // Two weeks of evaluations every 30 seconds stay quick to read.
   var big=new StoryLog();Beats(big,Lab0.AddDays(-14),Lab0);big.Read(file(SocialHead,new[]{tok(a,"Acelerando",Lab0.AddDays(-14))}));var clock=System.Diagnostics.Stopwatch.StartNew();for(int i=0;i<20000;i++)big.At(a,Lab0.AddMinutes(-i));Check(clock.ElapsedMilliseconds<2000,"consulta rapida: "+clock.ElapsedMilliseconds+" ms");
  }

  static void LabEntry524(){
   var s=new ReplaySettings();var all=LabVariant.For(s);Func<string,LabVariant> get=id=>all.Single(v=>v.Id==id);var rise=Track(Enumerable.Range(1,30).Select(i=>1+i*.004).ToArray());
   DateTime at0=LabRun.Of(CaseOf(rise),Same524,s,null).Entry,early=LabRun.Of(CaseOf(rise),get("entrada-sinal"),s,null).Entry,later=LabRun.Of(CaseOf(rise),get("entrada-30"),s,null).Entry,last=LabRun.Of(CaseOf(rise),get("entrada-120"),s,null).Entry;
   Check(at0==Lab0.AddSeconds(20)&&early==Lab0.AddSeconds(10)&&later==Lab0.AddSeconds(50)&&last==Lab0.AddSeconds(140),"entrada antecipada, original e atrasadas: "+string.Join(" ",new[]{early,at0,later,last}.Select(x=>(x-Lab0).TotalSeconds.ToString())));
   var gone=Track(Flat(1,30));foreach(var f in gone.Skip(4))f.Rows[0].Eligible.Clear();var lost=LabRun.Of(CaseOf(gone,true),get("entrada-120"),s,null);Check(lost.State==LabState.NoEntry&&lost.Why.Contains("filtros"),"atrasada nao entra se os filtros deixaram de passar: "+lost.State+" "+lost.Why);
   // Holes and missing quotes are never results.
   var hole=Track(1,1,1);var far=hole[5];far.Time=far.Rows[0].Seen=hole[4].Time.AddSeconds(121);Check(LabRun.Of(CaseOf(hole),Same524,s,null).State==LabState.Gap,"lacuna acima de 120 s");Check(LabRun.Of(CaseOf(Track(1,1)),Same524,s,null).State==LabState.Open&&LabRun.Of(CaseOf(Track(1,1),true),Same524,s,null).State==LabState.Gap,"sumiu das capturas com posicao aberta");
   var old=Track(.5);old[3].Rows[0].Seen=old[3].Time.AddSeconds(-46);Check(LabRun.Of(CaseOf(old),Same524,s,null).State==LabState.Open,"cotacao antiga nao vende");var suspect=Track(.1);suspect[3].Rows[0].Suspect=true;Check(LabRun.Of(CaseOf(suspect),Same524,s,null).State==LabState.Open,"liquidez suspeita nao vende");
   var blind=Track();blind.RemoveRange(1,2);Check(LabRun.Of(CaseOf(blind,true),Same524,s,null).State==LabState.NoData,"sem captura para confirmar e desconhecido, nao zero");
   // Narrative: only what had been written before the purchase counts.
   string ca=Hash(7);Func<string[],StoryLog> log=lines=>{var x=new StoryLog();x.Read(new StringReader(SocialHead+"\n"+string.Join("\n",lines)));Beats(x,Lab0.AddMinutes(-10),Lab0.AddMinutes(1));return x;};Func<string,StoryLog,LabState> ask=(id,x)=>LabRun.Of(CaseOf(Track(1,1)),get(id),s,x).State;
   Check(ask("narrativa",null)==LabState.NoData&&ask("narrativa",new StoryLog())==LabState.NoData,"sem registro social: sem dados");
   Check(ask("narrativa",log(new[]{SocialRow(Lab0.AddMinutes(-1),ca,"Acelerando","Mista")}))==LabState.Open&&ask("narrativa-organica",log(new[]{SocialRow(Lab0.AddMinutes(-1),ca,"Acelerando","Mista")}))==LabState.NoEntry&&ask("narrativa-organica",log(new[]{SocialRow(Lab0.AddMinutes(-1),ca,"Emergente","Orgânica provável")}))==LabState.Open,"narrativa confirmada e organica");
   Check(ask("narrativa",log(new[]{SocialRow(Lab0.AddSeconds(21),ca,"Acelerando","Mista")}))==LabState.NoData,"narrativa conhecida depois da compra nao conta");
   Check(ask("narrativa",log(new[]{SocialRow(Lab0.AddMinutes(-9),ca,"Acelerando","Mista"),SocialRow(Lab0.AddMinutes(-1),ca,"Sem vinculo","")}))==LabState.NoEntry,"vinculo encerrado");
   Check(ask("narrativa",log(new[]{SocialRow(Lab0.AddMinutes(-1),ca,"Indeterminada","Mista")}))==LabState.NoData,"indeterminada e falta de dados");
   var bad=log(new[]{"linha cortada",SocialRow(Lab0,"0x12","Acelerando","Mista")});Check(bad.Count==0&&bad.Bad==2,"linhas invalidas sao contadas");
   // Closed files are compressed by the program, and long sessions have several parts.
   string root=NewFolder(),dir=Path.Combine(root,"s1");Directory.CreateDirectory(dir);using(var f=File.Create(Path.Combine(dir,"social_tokens.csv.gz")))using(var z=new GZipStream(f,CompressionMode.Compress))using(var w=new StreamWriter(z))w.Write(SocialHead+"\r\n"+SocialRow(Lab0.AddMinutes(-9),ca,"Acelerando","Mista")+"\r\n");
   File.WriteAllText(Path.Combine(dir,"social_tokens-2.csv"),SocialHead+"\r\n"+SocialRow(Lab0.AddMinutes(-1),ca,"Sem vinculo","")+"\r\n");File.WriteAllText(Path.Combine(dir,"social_coverage.csv"),CoverHead+"\r\n"+string.Join("\r\n",Enumerable.Range(0,20).Select(i=>CoverRow(Lab0.AddSeconds(-30*i),StoryLog.Covered)).Reverse())+"\r\n");var both=StoryLog.Load(root);Check(both.Count==2&&both.At(ca,Lab0.AddMinutes(-5))==Story.Weak&&both.At(ca,Lab0)==Story.None,"partes da mesma sessao em ordem");Check(StoryLog.Load(Path.Combine(root,"nada")).Count==0,"sem pasta");
  }

  // Many separate operations. shape gives the prices after the purchase, in steps of 30 seconds.
  static MarketFrame[] Market524(int cases,Func<int,Random,double[]> shape,int seed=1,int every=30){
   var dice=new Random(seed);var by=new SortedDictionary<DateTime,List<MarketSample>>();Action<DateTime,MarketSample> put=(at,q)=>{List<MarketSample> l;if(!by.TryGetValue(at,out l))by[at]=l=new List<MarketSample>();l.Add(q);};
   for(int c=0;c<cases;c++){var t=Lab0.AddMinutes(c*every);var prices=new[]{1.0,1,1}.Concat(shape(c,dice)).ToArray();for(int i=0;i<80;i++){var q=Shot(Hash(c+1),t.AddSeconds(30*i),i<prices.Length?prices[i]:prices[prices.Length-1],i);if(i>8)q.Eligible.Clear();put(q.Seen,q);}}
   return by.Select(x=>Cycle(x.Key,false,x.Value.ToArray())).ToArray();
  }
  static LabReport Play524(MarketFrame[] frames,LabLook[] looks=null,ReplaySettings s=null){return LabReport.Run(new LabReport.Input{Book="Moderado",Source=LabReport.FromCaptures,Key="k",Frames=frames,Settings=s??Cheap524(),Trades=new LedgerPosition[0],Rejected=new ShadowStudy[0],Looks=looks??new LabLook[0]});}
  // Low costs, so that a short stop is not reached by the costs alone.
  static ReplaySettings Cheap524(){return new ReplaySettings{Gas=.01,Fee=.25,Slip=.5};}
  static double[] Noise(Random dice,double drift){double p=1;return Enumerable.Range(0,70).Select(i=>p*=1+drift+(dice.NextDouble()-.5)*.08).ToArray();}
  static void LabJudge524(){
   // A real and strong effect: many falls that a short stop cuts. It must be found and confirmed.
   Func<int,Random,double[]> falls=(c,d)=>Flat(1,6).Concat(d.NextDouble()<.7?new[]{.88,.7,.5,.45}:new[]{1.1,1.4,1.7,1.3}).ToArray();var r=Play524(Market524(260,falls));
   Check(r.Issue==null&&r.Cases.Count==260&&r.Verdict=="Candidata a nova coleta","efeito real confirmado: "+r.Verdict+" "+r.Advice);Check(r.Variants[r.Chosen].Id=="stop-0.5"&&r.Advice.Contains("Nada foi alterado"),"a escolhida e o stop curto: "+r.Variants[r.Chosen].Id);
   Check(r.Validate.Count(v=>v!=null)==2&&r.Validate[0]!=null,"so a original e a escolhida mostram a validacao");Check(r.Cases.Where(c=>c.Part==0).All(c=>c.Until<r.Cut)&&r.Cases.Where(c=>c.Part==1).All(c=>c.Signal>=r.Cut)&&r.Border>0,"nenhuma operacao cruza a fronteira");
   var again=Play524(Market524(260,falls));Check(again.Validate[again.Chosen].P==r.Validate[r.Chosen].P&&again.Validate[again.Chosen].Low==r.Validate[r.Chosen].Low,"mesmos dados, mesma resposta");
   // Works only in the first period.
   var turn=Play524(Market524(260,(c,d)=>c<175?falls(c,d):Flat(1,6).Concat(new[]{.88,1.4,1.7,1.9,1.5}).ToArray()));Check(turn.Chosen>0&&turn.Verdict=="Não confirmada","vantagem so no desenvolvimento nao passa: "+turn.Verdict);
   // Pure noise without costs, where no configuration can be better: with costs, buying less is a real advantage. Few of these markets may produce a suggestion.
   int found=0;for(int seed=0;seed<20;seed++)if(Play524(Market524(150,(c,d)=>Noise(d,0),seed+10),null,new ReplaySettings{Gas=0,Fee=0,Slip=0,Tolerance=5}).Verdict=="Candidata a nova coleta")found++;Check(found<=3,"ruido puro virou candidata em "+found+" de 20");Console.WriteLine("  ruido puro: "+found+" de 20 mercados viraram candidata");
   // Small samples.
   var few=Play524(Market524(40,falls));Check(few.Verdict=="Amostra insuficiente"&&few.Chosen==0&&few.State(1).Contains("de 60"),"amostra pequena: "+few.Verdict+" "+few.State(1));var middle=Play524(Market524(100,falls));Check(middle.Verdict=="Validação insuficiente"&&middle.Advice.Contains("Não mude"),"validacao pequena: "+middle.Verdict);
   var dense=Play524(Market524(260,falls,1,1));Check(dense.Verdict!="Candidata a nova coleta","muitas operacoes nas mesmas horas nao bastam: "+dense.Verdict+" "+dense.State(1));
   // Validation seen before makes the limit stricter. The same data again is not a new attempt.
   var look=r.Look();Check(Play524(Market524(260,falls),new[]{look}).Looks==0,"repetir os mesmos dados nao conta");var past=Enumerable.Range(1,3).Select(i=>new LabLook{Key=r.Mark,Cut=r.Cut,To=r.To.AddHours(-i)}).ToArray();Check(Play524(Market524(260,falls),past).Looks==3,"validacoes anteriores contam");Check(Play524(Market524(260,falls),past.Select(l=>new LabLook{Key="outra",Cut=l.Cut,To=l.To}).ToArray()).Looks==0,"outra carteira nao conta");
   // Incomplete captures are not a sample.
   var holes=Market524(260,(c,d)=>c%2==0?Flat(1,2):falls(c,d));foreach(var f in holes)f.Rows.RemoveAll(q=>q.Price==1&&q.Seen>=Lab0&&(q.Seen-Lab0).TotalMinutes%30>1.5&&(int)((q.Seen-Lab0).TotalMinutes/30)%2==0);var partial=Play524(holes);Check(partial.Verdict=="Amostra insuficiente"&&partial.State(1).StartsWith("Amostra incompleta",StringComparison.Ordinal),"metade sem desfecho: "+partial.State(1));
   Check(Play524(new MarketFrame[0]).Issue!=null&&Play524(Market524(1,falls).Take(19).ToArray()).Issue!=null,"poucas capturas");var other=Market524(60,falls);foreach(var f in other)f.Key="outros parametros";Check(Play524(other).Issue!=null,"parametros diferentes nao se misturam");
   // Recorded trades and rejected tokens use the same captures.
   var frames=Market524(12,(c,d)=>new[]{.88,.7,.5});var q0=frames.First(f=>f.Rows.Any(q=>q.Address==Hash(3))).Rows.First(q=>q.Address==Hash(3));var sale=new LedgerPosition{Address=Hash(3),Symbol="T",Pair=q0.Pair,Engine=ObservationResearch.CurrentEngine,Opened=q0.Seen.AddSeconds(60),Closed=q0.Seen.AddMinutes(5),Registered=-1.5};var foreign=new LedgerPosition{Address=Hash(4),Pair="0x1",Engine="V6",Opened=q0.Seen,Closed=q0.Seen,Registered=1};
   var input=new LabReport.Input{Book="Moderado",Source=LabReport.FromTrades,Key="k",Frames=frames,Settings=new ReplaySettings(),Trades=new[]{sale,foreign,new LedgerPosition{Address=Hash(5),Pair=q0.Pair,Engine=sale.Engine,Opened=q0.Seen.AddDays(-3),Closed=q0.Seen,Registered=1}},Rejected=new[]{new ShadowStudy{Address=Hash(6),Symbol="R",Profile="Moderado",Pair=Shot(Hash(6),Lab0,1,0).Pair,Started=Lab0.AddMinutes(150).AddSeconds(60)}}};
   var real=LabReport.Run(input);Check(real.Cases.Count==1&&real.NoQuote==1&&real.RecordedPairs==1&&real.Cases[0].Base[0].State==LabState.Closed&&Near(real.RecordedGap,Math.Abs(real.Cases[0].Base[0].Net+1.5)),"operacao registrada: comparada com o registro e motor antigo fora");
   Check(real.Cases[0].Base[real.Variants.FindIndex(v=>v.Id=="entrada-sinal")].Entry<real.Cases[0].Base[0].Entry,"sinal anterior encontrado nas capturas");input.Source=LabReport.FromShadow;var side=LabReport.Run(input);Check(side.Cases.Count==1&&side.Cases[0].Base[0].State==LabState.Closed&&side.Cases[0].Base[side.Variants.FindIndex(v=>v.Id=="entrada-sinal")].State==LabState.NoData,"rejeitada do Shadow simulada, sem sinal para antecipar");var plain=input.Rejected[0];var split=new ShadowStudy{Address=plain.Address,Symbol="R",Profile="Moderado",Pair=plain.Pair,Started=plain.Started.AddMinutes(-20),Experiment=CreatorSplit.Experiment};input.Rejected=new[]{split,plain};var both=LabReport.Run(input);input.Rejected=new[]{split};Check(both.Cases.Count==1&&both.Cases[0].Signal==side.Cases[0].Signal&&LabReport.Run(input).Cases.Count==0,"divergencia GoPlus/RPC fica fora das rejeitadas comuns");input.Rejected=new[]{plain};
   Check(LabReport.Run(input,()=>true)==null,"cancelamento");
  }

  static void LabArchive524(){
   string dir=Path.Combine(NewFolder(),"lab");int bad;
   Func<int,Random,double[]> falls=(c,d)=>d.NextDouble()<.7?new[]{.88,.7,.5}:new[]{1.1,1.4,1.7,1.3};var frames=Market524(30,falls);
   foreach(var f in frames){var idle=Shot(Hash(999),f.Time,1,0);idle.Eligible.Clear();f.Rows.Add(idle);var side=Shot(Hash(998),f.Time,1,0);side.Eligible.Clear();f.Rows.Add(side);}var shadow=new[]{new ShadowStudy{Address=Hash(998),Started=Lab0.AddHours(2)}};
   int half=frames.Length/2;LabArchive.Save(dir,frames.Take(half).ToArray(),shadow,DateTime.MinValue);var mark=LabArchive.Last(dir);Check(Math.Abs((mark-frames[half-1].Time).TotalSeconds)<1,"marca do ultimo arquivo");LabArchive.Save(dir,frames,shadow,mark);
   var back=LabArchive.Load(dir,"k",DateTime.MaxValue,out bad);Check(bad==0&&back.Count==frames.Length&&back.Select(f=>f.Time).Distinct().Count()==frames.Length,"tudo volta uma vez: "+back.Count+" de "+frames.Length);
   Check(back.All(f=>f.Rows.All(q=>q.Address!=Hash(999)))&&back.SelectMany(f=>f.Rows).Count(q=>q.Address==Hash(998))>100&&back.Where(f=>f.Time<Lab0.AddHours(1.9)).All(f=>f.Rows.All(q=>q.Address!=Hash(998))),"guarda aceitas e Shadow, a partir do inicio");
   // The comparison from the archive is the same as from memory, and archive plus replay do not count anything twice.
   Func<MarketFrame[],LabReport> run=live=>LabReport.Run(new LabReport.Input{Book="Moderado",Source=LabReport.FromCaptures,Key="k",Frames=live,Settings=Cheap524(),Trades=new LedgerPosition[0],Rejected=new ShadowStudy[0],Archive=dir});
   Func<LabReport,string> sum=x=>x.Cases.Count+"|"+string.Join(" ",x.Cases.SelectMany(c=>c.Base).Select(o=>o.State+o.Net.ToString("R",CultureInfo.InvariantCulture)));string direct=sum(Play524(frames));Check(sum(run(new MarketFrame[0]))==direct&&sum(run(frames.Skip(half-50).ToArray()))==direct&&sum(run(frames))==direct,"arquivo, mistura e memoria dao o mesmo resultado");
   Check(LabArchive.Load(dir,"outra",DateTime.MaxValue,out bad).Count==0,"outros parametros ficam fora");
   var files=Directory.GetFiles(dir,"*.gz");Check(files.Length==2&&files.Sum(f=>new FileInfo(f).Length)<400000,"compacto: "+files.Sum(f=>new FileInfo(f).Length));var cut=File.ReadAllBytes(files[0]);File.WriteAllBytes(files[0],cut.Take(cut.Length/2).ToArray());int left=LabArchive.Load(dir,"k",DateTime.MaxValue,out bad).Count;Check(bad==1&&left>0&&left<frames.Length,"arquivo cortado e ignorado e contado");
   File.WriteAllText(Path.Combine(dir,"capturas-x.txt.gz.tmp"),"resto");File.WriteAllText(Path.Combine(dir,"meu.txt"),"x");Check(LabArchive.Trim(dir,Lab0.AddDays(LabArchive.Days+3))==2&&File.Exists(Path.Combine(dir,"meu.txt")),"limpeza so dos proprios arquivos");LabArchive.Save(dir,frames.Take(50).ToArray(),shadow,DateTime.MinValue);Check(Directory.GetFiles(dir,"*.tmp").Length==0,"resto de queda removido");Check(LabArchive.Trim(dir,Lab0,10)==1,"limite de espaco");
  }

  static void FillLab(MainForm f){var frames=Market524(200,(c,d)=>d.NextDouble()<.6?new[]{.88+d.NextDouble()*.03,.7+d.NextDouble()*.1,.5,.45}:new[]{1.1,1.4,1.6+d.NextDouble()*.4,1.3});var shift=DateTime.UtcNow-frames.Last().Time;shift=TimeSpan.FromSeconds(Math.Floor(shift.TotalSeconds));f.frames.Clear();string key=f.ReplayKey();foreach(var x in frames){x.Key=key;x.Time+=shift;foreach(var q in x.Rows)q.Seen+=shift;}f.frames.AddRange(frames);}
  static void WaitLab(MainForm f){var limit=DateTime.UtcNow.AddSeconds(90);while(f.labBusy&&DateTime.UtcNow<limit){Application.DoEvents();System.Threading.Thread.Sleep(5);}Check(!f.labBusy,"comparacao terminou");}
  static void LabScreen524(FakeNet net){
   string data=NewFolder();
   using(var f=Open(data)){
    f.Show();f.Go("Laboratório",7);f.RunLab();WaitLab(f);Check(f.lab!=null&&f.lab.Issue!=null&&f.labAdvice.Text.Contains("Faltam capturas"),"sem capturas: "+f.labAdvice.Text);
    FillLab(f);f.labBook.SelectedItem="Moderado";string key=f.ReplayKey(),state=State(f);int orders=f.queues.Count;f.RunLab();Check(f.labBusy,"roda em segundo plano");WaitLab(f);var r=f.lab;Check(f.labIssue==null&&r.Issue==null&&r.Cases.Count>0,"comparacao: "+f.labIssue+r.Issue);
    Check(f.ReplayKey()==key&&State(f)==state&&f.queues.Count==orders,"o laboratorio nao muda parametros, carteiras nem ordens");Check(f.labVariants.RowCount==r.Variants.Count&&f.labOps.RowCount==Math.Min(500,r.Cases.Count)&&f.labSides.RowCount==r.Variants.Count,"tres listas");Check(f.labState.Text.Contains("Não indica lucro futuro"),"aviso permanente");
    int hidden=Enumerable.Range(1,r.Variants.Count-1).First(i=>i!=r.Chosen);var late=r.Cases.First(c=>c.Part==1);Check(r.Chosen>0&&f.LabHidden(late,hidden)&&!f.LabHidden(late,r.Chosen)&&!f.LabHidden(late,0),"validacao das outras fica oculta");
    string csv=Path.Combine(data,"lab.csv");f.WriteLab(csv);var lines=File.ReadAllLines(csv);Check(lines.Length==1+r.Cases.Count*r.Variants.Count&&lines.Any(l=>l.Contains("Oculta na validacao")),"CSV completo e sem abrir a validacao");
    Check(File.Exists(f.LabPath())&&f.LoadLooks().Count==1,"validacao vista fica registrada");f.RunLab();WaitLab(f);Check(f.LoadLooks().Count==1&&f.lab.Looks==0,"repetir nao soma");
    // Archive in the background. A folder that cannot be written does not touch anything else.
    f.labStoreNext=DateTime.MinValue;f.LabStep(DateTime.UtcNow);var limit=DateTime.UtcNow.AddSeconds(60);while(f.labStoring&&DateTime.UtcNow<limit){Application.DoEvents();System.Threading.Thread.Sleep(5);}Check(Directory.GetFiles(f.LabFolder(),"*.gz").Length==1&&f.labStoreIssue==null,"capturas arquivadas: "+f.labStoreIssue);
    f.LabStep(DateTime.UtcNow.AddMinutes(2));Check(!f.labStoring,"nao repete antes de 3 horas");Directory.Delete(f.LabFolder(),true);File.WriteAllText(f.LabFolder(),"x");f.labStored=DateTime.MinValue;f.labStoreNext=DateTime.MinValue;f.LabStep(DateTime.UtcNow);limit=DateTime.UtcNow.AddSeconds(60);while(f.labStoring&&DateTime.UtcNow<limit){Application.DoEvents();System.Threading.Thread.Sleep(5);}Check(f.labStoreIssue!=null&&!f.storageFault&&f.labStoreNext>DateTime.UtcNow.AddMinutes(8),"falha avisada, sem parar o agente");f.closing=true;
   }
   string path=Path.Combine(data,"laboratorio-v1.json");File.WriteAllText(path,"[{cortado");using(var f=Open(data)){f.LoadLooks();Check(!f.storageFault,"registro danificado nao para o agente");f.closing=true;}
  }
  static void CapturesLab524(Action<string,int,int,double,Action<MainForm>> one){
   Action<MainForm> open=f=>{FillLab(f);f.Go("Laboratório",7);f.labBook.SelectedItem="Moderado";f.lab=LabReport.Run(f.LabInput());f.labPick=f.lab.Chosen;f.RenderStrategies();};
   one("50-laboratorio-estrategias",1920,1080,1,open);one("50-laboratorio-estrategias-1366",1366,768,1,open);one("51-laboratorio-sem-dados",1366,768,1,f=>{f.Go("Laboratório",7);f.lab=LabReport.Run(new LabReport.Input{Book="Moderado",Source=LabReport.FromCaptures,Key="x",Frames=new MarketFrame[0],Settings=new ReplaySettings(),Trades=new LedgerPosition[0],Rejected=new ShadowStudy[0]});f.RenderStrategies();});
  }
 }
}
