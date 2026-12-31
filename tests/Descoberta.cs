using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Only for the tests: the time of the scanner passes without waiting for it.
 public static partial class PublicApi {
  internal static void TimePasses(double seconds){lock(GeckoBudgetLock){foreach(var c in GeckoCache.Values)c.Seen=c.Seen.AddSeconds(-seconds);GeckoBudget=new GeckoRate();}if(discoverySeen>DateTime.MinValue)discoverySeen=discoverySeen.AddSeconds(-seconds);}
  internal static void ResetDiscovery(){ResetGecko();discoverySeen=DateTime.MinValue;discoveryIds=new List<string>();}
  internal static string GeckoMemory(){lock(GeckoBudgetLock)return string.Join("|",GeckoCache.OrderBy(c=>c.Key,StringComparer.Ordinal).Select(c=>c.Key+c.Value.Seen.Ticks));}
 }
 public partial class MainForm {
  static partial void ScoutTests(Dictionary<string,Action> to,FakeNet net){
   to["p1 descoberta renovacao do scanner atual"]=()=>ScoutRenewal(net);to["p1 descoberta motivos de recusa"]=ScoutReasons;to["p1 descoberta eventos da fabrica"]=ScoutEvents;to["p1 descoberta pagina e intervalos"]=ScoutPages;to["p1 descoberta fila e prioridade"]=ScoutQueue;
   to["p1 descoberta resultado e comparacao"]=ScoutResults;to["p1 descoberta reavaliacao"]=ScoutAgain;to["p1 descoberta janela"]=()=>ScoutWindow(net);to["p1 descoberta falhas da cadeia"]=()=>ScoutFaults(net);to["p1 descoberta fontes hostis"]=()=>ScoutHostile(net);to["p1 descoberta carga"]=()=>ScoutLoad(net);to["p1 descoberta mundo simulado"]=ScoutWorld;
  }
  static partial void ScoutWeb(List<Func<WebAsk,string>> to){
   to.Add(a=>a.Study!=StudiesP1.Candidate||!a.Url.StartsWith("https://api.dexscreener.com/tokens/v1/bsc/0x",StringComparison.Ordinal)?null:"["+string.Join(",",a.Url.Split('/').Last().Split(',').Select((ca,i)=>"{\"chainId\":\"bsc\",\"dexId\":\"pancakeswap\",\"pairAddress\":\"0xa"+ca.Substring(3)+"\",\"baseToken\":{\"address\":\""+ca+"\",\"symbol\":\"D"+i+"\",\"name\":\"D\"},\"priceUsd\":"+(i%7==3?"null":"\"0.0012\"")+",\"liquidity\":{\"usd\":"+(i%7==3?"0":"9000")+"},\"volume\":{\"m5\":400},\"txns\":{\"m5\":{\"buys\":9,\"sells\":4}},\"marketCap\":50000,\"pairCreatedAt\":1767225600000}"))+"]");
  }
  static readonly DateTime D0=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);
  static string DCa(int n){return "0xd"+n.ToString("x").PadLeft(39,'0');}static string DPair(int n){return "0xe"+n.ToString("x").PadLeft(39,'0');}
  static ChainLog Born(int n,long block,bool v3=false,string quote=null,bool swap=false){
   Func<string,string> w=a=>"0x"+a.Substring(2).PadLeft(64,'0');string a0=w(DCa(n)),a1=w(quote??FakeNet.Wbnb);string pair=DPair(n).Substring(2).PadLeft(64,'0'),other="1".PadLeft(64,'0');
   return new ChainLog{Address=v3?FactoryLog.V3:FactoryLog.V2,Block=block,Index=n,Tx="0x"+n.ToString("x").PadLeft(64,'0'),Topics=v3?new[]{FactoryLog.PoolCreated,swap?a1:a0,swap?a0:a1,w("0x9c4")}:new[]{FactoryLog.PairCreated,swap?a1:a0,swap?a0:a1},Data="0x"+(v3?other+pair:pair+other)};
  }

  // Study 23, with the code of the scanner itself: a cycle each 30 s, and the page of new pools only downloaded every 180 to 240 s.
  static void ScoutRenewal(FakeNet net){
   net.ResetChain();net.Pools.Clear();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});PublicApi.ResetLimits();PublicApi.ResetDiscovery();var at=new List<double>();int hits=net.Count("geckoterminal"),asked=0;
   try{
    // The answer of a source takes a moment, so the 90 s of the scanner are never complete in the third cycle.
    for(int c=0;c<=32;c++){var w=Stopwatch.StartNew();PublicApi.Scan(new string[0]);int now=net.Count("geckoterminal");if(now>hits)at.Add(c*30);hits=now;PublicApi.TimePasses(29.9-w.Elapsed.TotalSeconds);}
    var gaps=at.Zip(at.Skip(1),(a,b)=>b-a).ToArray();Console.WriteLine("  ciclo de 30 s, pagina de pools novos baixada em: "+string.Join(", ",at)+" s");
    Check(gaps.Length>=3&&gaps.All(g=>g==240),"com ciclo de 30 s, a pagina so e baixada a cada 240 s: "+string.Join(" ",gaps));
    PublicApi.ResetDiscovery();at.Clear();hits=net.Count("geckoterminal");for(int c=0;c<=32;c++){PublicApi.Scan(new string[0]);int now=net.Count("geckoterminal");if(now>hits)at.Add(c*30);hits=now;PublicApi.TimePasses(30.5);}gaps=at.Zip(at.Skip(1),(a,b)=>b-a).ToArray();
    Check(gaps.Length>=3&&gaps.All(g=>g==180),"no melhor caso, 180 s: "+string.Join(" ",gaps));
    // A refusal of the budget also restarts the wait, although nothing arrived.
    PublicApi.ResetDiscovery();net.Down.Add("geckoterminal");PublicApi.Scan(new string[0]);net.Down.Clear();hits=net.Count("geckoterminal");PublicApi.TimePasses(60);PublicApi.Scan(new string[0]);asked=net.Count("geckoterminal")-hits;Check(asked==0,"depois de uma falha, o scanner espera os mesmos 90 s sem nenhum pool novo");
   }finally{net.Down.Clear();net.Pools.Clear();PublicApi.ResetDiscovery();}
  }

  static void ScoutReasons(){
   Action<WaitKind,string> each=(k,list)=>{foreach(var r in list.Split(';'))foreach(var prefix in new[]{"","Pesquisa: ","Pesquisa: Nenhum perfil: "})Check(Recheck.Of(prefix+r)==k,"motivo: "+prefix+r+" -> "+Recheck.Of(prefix+r));};
   each(WaitKind.Source,"Aguardando auditoria GoPlus;Falha de fonte GoPlus;Aguardando confirmacao do contrato no RPC;Candles adiados pelo limite local;Falha de fonte GeckoTerminal / candles;Aguardando candles suficientes;Falha de fonte RPC BSC;Aguardando evidencias BSC;Cotacao desatualizada;Preço antigo para entrada;Cotacao: aguardando fonte independente;Cotacao: divergencia / confirmacao nao valida");
   each(WaitKind.Missing,"Permissoes nao verificadas: cannot_sell_all;Impostos nao verificados;Distribuicao insuficiente: Top EOA ;Volume 5m nao verificado;Market cap nao verificado;Idade do pool nao verificada;Momentum: dados ausentes;Cotacao: preco / liquidez nao verificavel;Vinculos creator ainda nao verificados;Amostra BSC pequena (<5 transferencias / 3 destinos);Custo ida/volta >= stop ou cotacao incompleta");
   each(WaitKind.Market,"Liquidez abaixo de 3000;Volume 5m abaixo de 150;Momentum nao confirmado;Oportunidade abaixo de 35;Market cap abaixo do minimo;Pool jovem demais;Sem setup da estrategia selecionada;Estrutura grafica baixista;Corpos muito uniformes (indicio)");
   each(WaitKind.Final,"Alerta critico contrato;Alerta critico contrato: hidden_owner;Alerta critico: paused no RPC;Impostos acima de 5% ou invalidos;Concentracao acima do limite;Concentracao em contratos nao classificados;Concentracao de destinatarios em bloco (indicio);Divergencia: proxy RPC / GoPlus;Divergencia Top EOA;Divergencia de holders verificada;Pool acima da idade maxima;Market cap acima do maximo;Sobreposicao creator / destinatarios (indicio);Padrao repetido de destinatarios (indicio);Liquidez suspeita;Cotacao: Curva Four.meme (somente pesquisa)");
   each(WaitKind.Wallet,"Armazenamento bloqueado;Agente pausado;Ja operado neste livro;Limite de posicoes;Saldo virtual insuficiente");
   Check(Recheck.Of(null)==WaitKind.Unknown&&Recheck.Of("texto novo")==WaitKind.Unknown&&!Recheck.Passing(WaitKind.Unknown),"motivo desconhecido nao e reavaliado, e aparece como nao classificado");
   Check(Recheck.After(WaitKind.Source,0).TotalSeconds==60&&Recheck.After(WaitKind.Source,1).TotalSeconds==120&&Recheck.After(WaitKind.Market,9).TotalSeconds==900,"espera que dobra ate 15 minutos");
   // What the filters really say, and not only this list.
   var random=new Random(7);var said=new HashSet<string>();foreach(var t in Enumerable.Range(0,3000).Select(i=>Random521(random,i)))foreach(var p in PaperProfile.All){string r=p.MarketGate(t)??ProfileSettings.Defaults().Profiles[p.Name].Gate(t)??PaperProfile.SecurityGate(t,55,30);if(r!=null)said.Add(r);}
   Check(said.Count>8,"motivos produzidos: "+said.Count);foreach(var r in said)Check(Recheck.Of(r)!=WaitKind.Unknown,"motivo do motor sem classe: "+r);
  }

  static void ScoutEvents(){
   string why;foreach(bool v3 in new[]{false,true})foreach(bool swap in new[]{false,true}){var p=FactoryLog.Read(Born(7,10,v3,null,swap),out why);Check(p!=null&&why==null&&p.CA==DCa(7)&&p.Pair==DPair(7)&&p.Quote==FakeNet.Wbnb&&p.Block==10,"evento lido, V3="+v3+" invertido="+swap);}
   Check(FactoryLog.Read(Born(7,10,false,DCa(8)),out why)==null&&why=="par sem moeda conhecida","dois tokens desconhecidos: nao se escolhe um");var both=Born(7,10,false,FakeNet.Usdt);both.Topics[1]="0x"+FakeNet.Wbnb.Substring(2).PadLeft(64,'0');Check(FactoryLog.Read(both,out why)==null&&why=="par entre duas moedas conhecidas","WBNB com USDT nao e um token novo");
   foreach(var bad in new Action<ChainLog>[]{l=>l.Data="0x",l=>l.Data=null,l=>l.Topics=new string[0],l=>l.Topics=null,l=>l.Topics[1]="0x1",l=>l.Topics[1]="0xff"+l.Topics[1].Substring(4),l=>l.Topics[0]=SwapCodec.Transfer,l=>l.Data="0x"+new string('0',128)}){var l=Born(7,10);bad(l);Check(FactoryLog.Read(l,out why)==null&&why=="evento ilegível","evento ilegivel nunca vira pool");}
   Check(FactoryLog.Read(null,out why)==null,"sem evento");
  }

  static NewPage DPage(DateTime seen,params int[] rows){return new NewPage{Seen=seen,Rows=rows.Select(n=>new PageRow{CA=DCa(n),Pair=DPair(n),Created=seen.AddSeconds(-n)}).ToArray()};}
  static void ScoutPages(){
   var r=new Renewals();var none=TimeSpan.Zero;Check(r.See(null,none)==null,"sem pagina");var a=r.See(DPage(D0,1,2,3),none);Check(a[0]==null&&(int)a[1]==3&&(bool)a[3]==false&&(double?)a[4]==1&&(double?)a[5]==3,"primeira pagina nao tem intervalo");
   Check(r.See(DPage(D0,1,2,3),none)==null&&r.Count==1,"a mesma pagina lida outra vez nao conta");var b=r.See(DPage(D0.AddSeconds(210),3,4,5),none);Check((double?)b[0]==210&&(int)b[2]==2&&(bool)b[3]==false&&r.Full==0,"intervalo e linhas novas");var c=r.See(DPage(D0.AddSeconds(420),6,7),none);Check((bool)c[3]&&r.Full==1&&r.Gaps.SequenceEqual(new[]{210.0,210}),"pagina sem repeticao pode ter perdido pools");
   var s=new WatchSpans();s.See(D0,D0.AddSeconds(60),5);s.See(D0.AddSeconds(58),D0.AddSeconds(120),5);s.See(D0.AddSeconds(200),D0.AddSeconds(260),5);Check(s.Spans.Count==2&&s.Covers(D0,D0.AddSeconds(120))&&!s.Covers(D0.AddSeconds(100),D0.AddSeconds(210))&&Close(s.Hours,180/3600.0),"periodo com buraco nao e olhado");
  }

  static DiscoveryBook Book0(){return new DiscoveryBook(D0);}
  static NewPool DNew(int n,int? pair=null){return new NewPool{CA=DCa(n),Pair=DPair(pair??n),Quote=FakeNet.Wbnb,Block=n};}
  static Token DToken(int n,double price,DateTime seen,double liquidity=20000,int? pair=null){var t=Quote(DPair(pair??n),price,liquidity);t.Address=DCa(n);t.Seen=seen;return t;}
  static Dictionary<string,Token> DRows(params Token[] rows){return rows.ToDictionary(t=>t.Address,StringComparer.OrdinalIgnoreCase);}
  static readonly string[] nobody=new string[0];
  static void ScoutQueue(){
   var b=Book0();b.OnChain(DNew(1),D0,D0.AddSeconds(20));b.OnChain(DNew(1),D0,D0.AddSeconds(80));Check(b.All.Count==1&&b.Got("evento repetido")==1,"evento lido duas vezes e um pool so");
   b.OnChain(DNew(1,501),D0.AddSeconds(90),D0.AddSeconds(100));Check(b.All.Count==1&&b.All[0].Pools.Count==2&&b.Got("outro pool do mesmo token")==1&&b.All[0].Created==D0,"outro pool do mesmo token fica no mesmo caso");
   b.Heard(DCa(1).ToUpperInvariant().Replace("0X","0x"),DPair(1).ToUpperInvariant(),"pancakeswap","A",1,1000,1,D0.AddSeconds(110),true,false);Check(b.All.Count==1&&b.All[0].Scan==D0.AddSeconds(110),"endereco em maiusculas e o mesmo token");
   b.Heard(DCa(2),DPair(2),"pancakeswap","A",1,1000,600,D0.AddSeconds(110),true,false);Check(b.All.Count==1,"token anterior ao estudo nao entra na comparacao, mesmo com o mesmo simbolo");b.Heard(DCa(3),DPair(3),"pancakeswap","A",1,1000,1,D0.AddSeconds(130),false,false);Check(b.All.Count==1,"cotacao que nao veio do scanner nao e descoberta");
   // The three kinds of request share the 30 places, and what one leaves goes to the others.
   b=Book0();var t=D0.AddMinutes(20);for(int i=10;i<60;i++)b.OnChain(DNew(i),D0.AddSeconds(i),D0.AddMinutes(1));for(int i=100;i<130;i++){b.OnChain(DNew(i),D0,D0.AddMinutes(1));b.Heard(DCa(i),DPair(i),"pancakeswap","B",1,1000,1,t.AddMinutes(-5.5),false,false);}
   for(int i=200;i<230;i++){b.OnChain(DNew(i),D0,D0.AddMinutes(1));b.Heard(DCa(i),DPair(i),"pancakeswap","C",1,1000,1,t.AddMinutes(-3.5),true,false);b.Decided(DCa(i),DPair(i),"pancakeswap",i%2==0?"Momentum nao confirmado":"Aguardando auditoria GoPlus",true,t.AddMinutes(-3.4));}
   var pick=b.Pick(t);Func<string,int> of=w=>pick.Count(a=>a.Why==w);Check(pick.Count==30&&of("primeira cotação")==12&&of("resultado")==10&&of("reavaliação")==8,"partes: "+of("primeira cotação")+" "+of("resultado")+" "+of("reavaliação"));Check(pick.Select(a=>a.Case.CA).Distinct().Count()==30,"cada token uma vez");
   Check(pick.Where(a=>a.Why=="reavaliação").All(a=>a.Case.Wait==WaitKind.Source),"espera de fonte antes de medida de mercado");Check(pick.Where(a=>a.Why=="primeira cotação").Select(a=>a.Case.CA).SequenceEqual(Enumerable.Range(48,12).Reverse().Select(DCa)),"o mais novo primeiro");
   Check(b.All.Sum(c=>c.Skipped)==50+30+30-30,"quem cedeu a vez e contado");b.Asking(pick,t);var next=b.Pick(t.AddSeconds(5));Check(!next.Any(a=>a.Why=="primeira cotação"&&pick.Contains(a))&&next.Where(a=>a.Why=="primeira cotação").All(a=>a.Case.Asks==0),"quem foi perguntado espera a vez");
   var few=Book0();for(int i=0;i<40;i++)few.OnChain(DNew(i+1),D0,D0);Check(few.Pick(D0.AddSeconds(1)).Count==30&&few.Pick(D0.AddSeconds(1),10).Count==10,"nunca mais de 30 tokens em um pedido");
   // A pool without a quote is asked less and less, and ends without an invented result.
   b=Book0();b.OnChain(DNew(1),D0,D0);int asks=0;for(int s=0;s<=3660;s+=10){var now=D0.AddSeconds(s);var p=b.Pick(now);if(p.Count>0){asks++;b.Asking(p,now);b.Answered(p,nobody,DRows(),x=>true,now);}b.Step(now);}
   Check(asks>=6&&asks<=12,"poucos pedidos por um pool sem cotacao: "+asks);Check(b.All[0].End=="sem cotação em 60 minutos"&&!b.All[0].Price.HasValue&&b.All[0].Moves.Count==0&&DiscoveryBook.Side(b.All[0])==DiscoveryBook.NoQuote,"sem cotacao continua sem cotacao");
   // A failure of the source is not an answer.
   b=Book0();b.OnChain(DNew(1),D0,D0);var ask=b.Pick(D0);b.Asking(ask,D0);b.Answered(ask,new[]{DCa(1)},DRows(),x=>true,D0);Check(b.All[0].Empty==0&&b.Got("pedidos sem resposta")==1&&b.Pick(D0.AddSeconds(59)).Count==0&&b.Pick(D0.AddSeconds(60)).Count==1,"falha da fonte: tenta de novo e nao conta como pool sem par");
   b=Book0();for(int i=0;i<DiscoveryBook.MostOpen+5;i++)b.OnChain(DNew(i+1),D0,D0);Check(b.Running==DiscoveryBook.MostOpen&&b.Got("sem vaga no estudo")==5,"limite de casos, com a falta contada");
  }

  static void ScoutResults(){
   var b=Book0();var shut=new List<string>();b.Finished=c=>shut.Add(c.CA);for(int k=0;k<=5400;k+=30)b.ScanOn.See(D0.AddSeconds(k),D0.AddSeconds(k),180);b.ChainOn.See(D0,D0.AddMinutes(30),5);
   // 1: both saw it, the candidate 100 s earlier. 2: only the candidate. 3: only the scanner. 4: without quote. 5: it was born when the chain was not being read.
   foreach(int n in new[]{1,2,4})b.OnChain(DNew(n),D0.AddSeconds(60),D0.AddSeconds(90));b.OnChain(DNew(5),D0.AddMinutes(40),D0.AddMinutes(41));b.Heard(DCa(3),DPair(3),"uniswap","X",1,9000,1,D0.AddSeconds(200),true,true);
   var ask=b.Pick(D0.AddSeconds(100));b.Asking(ask,D0.AddSeconds(100));b.Answered(ask,nobody,DRows(DToken(1,1,D0.AddSeconds(100)),DToken(2,2,D0.AddSeconds(100))),x=>x.Address==DCa(2),D0.AddSeconds(100));b.Heard(DCa(1),DPair(1),"pancakeswap","X",1.1,20000,2,D0.AddSeconds(200),true,true);
   var c1=b.Find(DCa(1));var c2=b.Find(DCa(2));Check(c1.Price==1&&c1.High==10&&c1.Moves.Count==0,"a referencia e a primeira cotacao util, e uma leitura fora da janela nao mede horizonte");
   Check(b.Pick(D0.AddSeconds(150)).All(a=>a.Case.CA!=DCa(1)),"dentro da janela ainda nao venceu");var q=D0.AddSeconds(100).AddMinutes(5);b.Heard(DCa(2),DPair(9),"pancakeswap","X",50,20000,2,q.AddSeconds(10),false,false);Check(c2.Moves.Count==0&&!(c2.High>0),"outro pool do token nao mede este");
   b.Heard(DCa(2),DPair(2),"pancakeswap","X",3.2,20000,2,q.AddSeconds(20),false,false);Check(c2.Moves["5"]==60&&c2.Depths["5"]==20000&&c2.High==60,"variacao aos 5 minutos");b.Heard(DCa(2),DPair(2),"pancakeswap","X",1,150,2,q.AddSeconds(300),false,false);Check(c2.Dry&&c2.DryAt==q.AddSeconds(300)&&!(c2.Low<0),"pool esvaziado: o preco que sobra nao e medida");
   b.Heard(DCa(1),DPair(1),"pancakeswap","X",.5,18000,60,D0.AddSeconds(100).AddMinutes(61),false,false);Check(c1.Moves["60"]==-50&&!c1.Moves.ContainsKey("15"),"o horizonte perdido fica sem valor");
   b.Step(D0.AddMinutes(80));Check(shut.Count==4&&c1.End=="acompanhado em parte"&&c2.End=="perdeu a liquidez","desfechos: "+shut.Count+" "+c1.End+" "+c2.End);b.Step(D0.AddMinutes(102));
   Check(b.Fair(c1)&&!b.Fair(b.Find(DCa(5))),"pool que nasceu sem leitura da cadeia fica fora");var s=DiscoverySummary.Of(b);Func<string,DiscoveryGroup> g=x=>s.Groups.Single(y=>y.Side==x);
   Check(s.Fair==4&&s.Unfair==1&&g(DiscoveryBook.Both).All==1&&g(DiscoveryBook.Only).All==1&&g(DiscoveryBook.Missed).All==1&&g(DiscoveryBook.NoQuote).All==1&&s.Groups.Sum(x=>x.All)==s.Fair,"cada pool em um grupo so");
   Check(g(DiscoveryBook.Only).Dry==1&&g(DiscoveryBook.Only).Rose==1&&g(DiscoveryBook.Only).Move==-100&&g(DiscoveryBook.Only).Passed==1,"a perda total entra na mediana");Check(g(DiscoveryBook.Missed).Unknown==1&&g(DiscoveryBook.Missed).Measured==0&&!g(DiscoveryBook.Missed).Move.HasValue,"sem medida e desconhecido, nunca zero");
   Check(s.Lead.SequenceEqual(new[]{100.0,0})&&s.Delays["criação até a primeira cotação do scanner"].Contains(140)&&s.Delays["criação até a primeira cotação com o candidato"].SequenceEqual(new[]{40.0,40,60}),"tempos dos dois lados");
   Check(b.Cells(c1).Length==DiscoveryBook.Header.Split(',').Length&&g(DiscoveryBook.Both).Cells().Length==DiscoveryGroup.Header.Split(',').Length,"colunas");Check(b.Cells(b.Find(DCa(4)))[8]!=null&&b.Cells(b.Find(DCa(4)))[10]==null&&b.Cells(b.Find(DCa(4)))[25]==null,"ausente fica vazio");
   // The file gives back the same book, in the time zone of Brazil too.
   var js=ScoutJson();var x2=js.Deserialize<ScoutState>(js.Serialize(new ScoutState{Book=b,Next=77}));x2.Book.Rebuild();Check(x2.Next==77&&x2.Book.All.Count==b.All.Count&&x2.Book.All.Zip(b.All,(p,r)=>string.Join("|",x2.Book.Cells(p).Select(DiagnosticsLog.Cell))==string.Join("|",b.Cells(r).Select(DiagnosticsLog.Cell))).All(ok=>ok)&&x2.Book.Find(DCa(1))!=null&&x2.Book.Fair(x2.Book.Find(DCa(1))),"gravar e ler nao muda nada");
   b.Step(D0.AddDays(4));Check(b.All.Count==0&&b.Find(DCa(1))==null,"memoria com prazo");
  }

  static void ScoutAgain(){
   var b=Book0();b.Decided(DCa(1),DPair(1),"pancakeswap","Pesquisa: Volume 5m nao verificado",true,D0);b.Decided(DCa(2),DPair(2),"pancakeswap","Alerta critico contrato",true,D0);b.Decided(DCa(3),DPair(3),"pancakeswap","Limite de posicoes",true,D0);b.Decided(DCa(4),DPair(4),"pancakeswap","COMPRA VIRTUAL",false,D0);
   Check(b.All.Count==1&&b.All[0].CA==DCa(1),"so a recusa que pode passar abre um caso");var c=b.All[0];Check(!b.Fair(c),"e nao entra na comparacao de descoberta");
   // While the scanner sees the token, it judges it again by itself.
   for(int s=0;s<=300;s+=30){b.Heard(DCa(1),DPair(1),"pancakeswap","A",1,5000,500,D0.AddSeconds(s),true,false);Check(b.Pick(D0.AddSeconds(s+1)).Count==0,"no radar, nenhuma consulta");}
   Check(b.Pick(D0.AddSeconds(389)).Count==0,"menos de 90 s fora do radar");var p=b.Pick(D0.AddSeconds(391));Check(p.Count==1&&p[0].Why=="resultado"||p.Count==1&&p[0].Why=="reavaliação","fora do radar: volta a ser consultado");
   var now=D0.AddSeconds(500);p=b.Pick(now);Check(p.Single().Why=="reavaliação","reavaliacao");b.Asking(p,now);b.Answered(p,nobody,DRows(DToken(1,1.2,now)),x=>false,now);Check(!FoundCase.Is(c.Back)&&c.Checks==1&&c.NextCheck==now.AddSeconds(240),"ainda recusado: espera o dobro");
   now=now.AddSeconds(241);p=b.Pick(now);b.Asking(p,now);b.Answered(p,nobody,DRows(DToken(1,1.3,now)),x=>true,now);Check(c.Back==now&&FoundCase.Is(c.Passed)&&!FoundCase.Is(c.NowPassed),"passou depois");var s2=DiscoverySummary.Of(b);Check(s2.Recheckable==1&&s2.Rechecked==1&&s2.Returned==1&&s2.ReturnedAlone==1,"o scanner atual nao viu");
   int more=0;for(int s=0;s<7200;s+=60){var at=now.AddSeconds(s);foreach(var a in b.Pick(at)){if(a.Why=="reavaliação")more++;b.Asking(new[]{a},at);b.Answered(new[]{a},nobody,DRows(DToken(1,1.3,at)),x=>true,at);}}Check(c.Checks<=Recheck.Times,"no maximo "+Recheck.Times+" reavaliacoes: "+c.Checks);
   b=Book0();b.Decided(DCa(1),DPair(1),"d","Momentum nao confirmado",true,D0);b.Decided(DCa(1),DPair(1),"d","Alerta critico contrato",true,D0.AddSeconds(30));b.Heard(DCa(1),DPair(1),"d","A",1,5000,1,D0.AddSeconds(40),false,false);Check(b.Pick(D0.AddMinutes(20)).Count==0,"um motivo definitivo encerra a reavaliacao");
  }

  static void ScoutOn(MainForm f,FakeChain chain,bool candidate=true){Studies.Use(new Dictionary<string,bool>{{StudiesP1.Discovery,true},{StudiesP1.Candidate,candidate},{Studies.Access,true}});SpareChain.Now=chain;SpareWeb.Now=new SpareWeb();f.ScoutOpen();}
  static void ScoutWindow(FakeNet net){
   net.ResetChain();net.Pools.Clear();PublicApi.ResetLimits();PublicApi.ResetDiscovery();string data=NewFolder();var chain=new FakeChain{Head=5000};chain.Start=DateTime.UtcNow.AddSeconds(-5000*.45);
   try{
    using(var f=Open(data)){
     foreach(var x in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer})x.Stop();f.chainTimer.Stop();Check(!ScoutLooks,"desligado por padrao");SpareChain.Now=chain;int calls=net.Count("dexscreener")+net.Count("geckoterminal");
     f.ScoutTick(DateTime.UtcNow);Application.DoEvents();Check(chain.Requests==0&&net.Count("dexscreener")+net.Count("geckoterminal")==calls,"desligado: nenhuma consulta");Check(f.scout==null&&!Directory.Exists(Path.Combine(data,"estudos-cadeia","descoberta"))&&f.ChainReports().All(x=>x.Title!="Scanner e descoberta")&&f.ScoutText().StartsWith("Desligado"),"desligado: nada guardado, nenhuma pasta");ScoutOn(f,chain,false);
     // The page that the scanner has in memory is read, and it stays the same.
     net.NewPools="{\"data\":[{\"id\":\"bsc_"+DPair(30)+"\",\"attributes\":{\"address\":\""+DPair(30)+"\",\"pool_created_at\":\""+DateTime.UtcNow.AddSeconds(1).ToString("yyyy-MM-ddTHH:mm:ssZ")+"\",\"reserve_in_usd\":\"9000\"},\"relationships\":{\"base_token\":{\"data\":{\"id\":\"bsc_"+DCa(30)+"\"}}}}]}";net.Pools.Add(new FakePool{CA=DCa(30),Pair=DPair(30)});
     f.scout.Began=DateTime.UtcNow.AddMinutes(-1);var rows=PublicApi.Scan(new string[0]);string memory=PublicApi.GeckoMemory();calls=net.Count("geckoterminal");Check(rows.Any(t=>t.Address==DCa(30)),"o scanner recebeu a pagina");f.TrackQuotes(rows,"Scanner");f.ScoutTick(DateTime.UtcNow.AddSeconds(6));
     var c=f.scout.Find(DCa(30));Check(c!=null&&FoundCase.Is(c.Page)&&FoundCase.Is(c.Scan)&&f.renewals.Count==1,"pagina e cotacao do scanner anotadas");Check(PublicApi.GeckoMemory()==memory&&net.Count("geckoterminal")==calls,"a memoria do scanner nao muda e nada e pedido outra vez");
     f.ScoutTick(DateTime.UtcNow.AddSeconds(12));Application.DoEvents();Check(chain.Requests==0&&f.scoutPageSent==1&&f.scoutQuoteWait=="desligado","so a medicao: nenhuma consulta, e o pedido do scanner contado");
     // The chain: two new pools, one of them with a quote. The other one still has no liquidity in the source.
     chain.Events.Add(Born(31,4990));chain.Events.Add(Born(32,4995,true));chain.Events.Add(Born(30,4980));net.Pools.Add(new FakePool{CA=DCa(31),Pair=DPair(31),Liquidity=8000});ScoutOn(f,chain);string money=State(f),known=string.Join("|",f.tokens.Keys);int dex=net.Count("dexscreener");calls=net.Count("geckoterminal");
     var now=DateTime.UtcNow;Wait(f.ScoutFactories(now));Check(f.scoutChainWait==""&&f.scout.Find(DCa(31))!=null&&f.scout.Find(DCa(32))!=null&&f.scoutNext==5001,"pools lidos na cadeia: "+f.scoutChainWait);Check(chain.Studies.All(s=>s==StudiesP1.Candidate)&&chain.Requests==3,"tres perguntas em nome do estudo");
     var c31=f.scout.Find(DCa(31));Check(Math.Abs((c31.Created-chain.At(4990)).TotalSeconds)<1&&c31.Born=="cadeia"&&c.Born=="cadeia"&&FoundCase.Is(c.Chain),"hora da criacao pelo bloco");
     Wait(f.ScoutQuotes(DateTime.UtcNow));Check(net.Count("dexscreener")==dex+1&&net.Count("geckoterminal")==calls,"um pedido so, e nenhum na GeckoTerminal: "+f.scoutQuoteWait);Check(FoundCase.Is(c31.Quoted)&&c31.Price==1&&!FoundCase.Is(c31.Scan)&&DiscoveryBook.Side(c31)==DiscoveryBook.Only,"cotado so pelo candidato");Check(f.scout.Find(DCa(32)).Empty==1&&!f.scout.Find(DCa(32)).Price.HasValue,"sem par na fonte continua desconhecido");
     Check(State(f)==money&&string.Join("|",f.tokens.Keys)==known,"o motor nao recebe os tokens do candidato, e nada foi comprado");f.scoutChainWait="";int before=net.Count("dexscreener");for(int i=0;i<10;i++){f.ScoutTick(DateTime.UtcNow);Application.DoEvents();}Check(net.Count("dexscreener")==before,"uma consulta a cada "+ScoutQuoteSeconds+" s, no maximo");
     for(int i=0;i<30;i++)((SpareWeb)SpareWeb.Now).Heard(new object[]{"api.dexscreener.com","","","",0,0,false,false,"util"});for(int i=0;i<30;i++)((SpareWeb)SpareWeb.Now).Heard(new object[]{"api.dexscreener.com","","","",0,0,false,false,"util"});foreach(var x in f.scout.All)x.NextFirst=DateTime.MinValue;int asks=f.scout.Find(DCa(32)).Asks;Wait(f.ScoutQuotes(DateTime.UtcNow));Check(net.Count("dexscreener")==before&&f.scoutQuoteWait.Contains("cota")&&f.scout.Find(DCa(32)).Asks==asks,"o agente usa a fonte inteira: o candidato espera, sem gastar a vez de ninguem");
     // Positions first
     ScoutOn(f,chain);f.monitoring=true;Check(f.ScoutYields(DateTime.UtcNow).Contains("monitor"),"o monitor passa primeiro");f.monitoring=false;Check(f.ScoutYields(DateTime.UtcNow)==null,"livre");f.Hold(W);f.monitorFailures=1;Check(f.ScoutYields(DateTime.UtcNow).Contains("falhou"),"posicao sem leitura: o estudo espera");f.monitorFailures=0;
     // The same block read again, and a stop longer than what the nodes keep
     int all=f.scout.All.Count;Wait(f.ScoutFactories(DateTime.UtcNow));Check(f.scout.All.Count==all&&f.scout.ChainOn.Spans.Count==1,"ler de novo nao cria casos");chain.Head+=ScoutSpan+500;Wait(f.ScoutFactories(DateTime.UtcNow));Check(f.scout.ChainOn.Spans.Count==2&&f.scoutNext==chain.Head+1,"parada longa: o periodo perdido fica como buraco");
     // A limit answered to the study does not stop the program.
     ScoutOn(f,chain);foreach(var x in f.scout.All)x.NextFirst=DateTime.MinValue;net.Limited.Add("dexscreener");Wait(f.ScoutQuotes(DateTime.UtcNow));net.Limited.Clear();Check(f.scout.Got("a fonte limitou o candidato")==1&&!PublicApi.Pressed(DateTime.UtcNow)&&PublicApi.FetchQuoteBatch(new[]{DCa(31)}).Failed.Count==0,"429 do estudo nao para as posicoes");
     var report=f.ChainReports().Single(r=>r.Title=="Scanner e descoberta").Text;Check(report.Contains("O scanner em uso não muda")&&report.Contains("Passar nos filtros de mercado não é aprovação")&&!report.Contains(DCa(31)),"relatorio");string stage=NewFolder();f.ExportChainStudies(stage);
     foreach(var name in new[]{"descoberta_casos.csv","descoberta_comparacao.csv","descoberta_tempos.csv","descoberta_contagens.csv"})Check(File.ReadAllLines(Path.Combine(stage,"estudos-cadeia",name)).Length>1,"exportado: "+name);Directory.Delete(stage,true);f.closing=true;f.CloseChainStudies();Check(!Moments.Listeners.Any(l=>l.Study=="descoberta")&&!LogTaps.Listeners.Any(l=>l.Study=="descoberta"),"para de ouvir");
    }
    Moments.Reset();using(var g=Open(data)){g.chainTimer.Stop();ScoutOn(g,chain);Check(g.scout.Find(DCa(31))!=null&&g.scoutNext==chain.Head+1&&g.scout.Find(DCa(31)).Price==1,"reabrir continua de onde parou");g.closing=true;g.CloseChainStudies();}
    Moments.Reset();File.WriteAllText(Path.Combine(data,"estudos-cadeia","descoberta","andamento.json"),"{quebrado");using(var g=Open(data)){g.chainTimer.Stop();ScoutOn(g,chain);Check(g.scout!=null&&g.scout.All.Count==0&&File.ReadAllText(Path.Combine(data,"estudos-cadeia","descoberta","andamento.json.ilegivel"))=="{quebrado","arquivo danificado e preservado, e o estudo recomeca");g.closing=true;}
   }finally{net.NewPools=null;net.Pools.Clear();net.Limited.Clear();PublicApi.ResetDiscovery();P1Clean();}
  }
  static void ScoutFaults(FakeNet net){
   net.Pools.Clear();PublicApi.ResetLimits();var chain=new FakeChain{Head=5000};chain.Start=DateTime.UtcNow.AddSeconds(-5000*.45);
   try{using(var f=Open(NewFolder())){
    f.chainTimer.Stop();ScoutOn(f,chain);chain.Events.Add(Born(1,4990));foreach(int skip in new[]{0,1,2}){chain.Fail=AskIssue.None;long before=f.scoutNext;int spans=f.scout.ChainOn.Spans.Count;int asked=chain.Requests;var real=SpareChain.Now;SpareChain.Now=new FailAt{Inner=chain,At=skip};Wait(f.ScoutFactories(DateTime.UtcNow));SpareChain.Now=real;Check(f.scoutNext==before&&f.scout.ChainOn.Spans.Count==spans&&f.scoutChainWait!=""&&f.scout.All.Count==0,"falha na pergunta "+skip+": nada avanca, nada e dado como lido");}
    chain.Off="desligado no teste";Wait(f.ScoutFactories(DateTime.UtcNow));Check(f.scoutChainWait=="desligado no teste","sem acesso, espera");chain.Off=null;
    // The two factories were read up to different blocks: only what both reached counts.
    chain.LogSpan=60;Wait(f.ScoutFactories(DateTime.UtcNow));Check(f.scoutNext<5001&&f.scout.All.Count==0,"leitura parcial para no ultimo bloco lido: "+f.scoutNext);for(int i=0;i<4;i++)Wait(f.ScoutFactories(DateTime.UtcNow));Check(f.scoutNext==5001&&f.scout.All.Count==1&&f.scout.ChainOn.Spans.Count==1,"a leitura seguinte completa, sem buraco");
    f.closing=true;}
   }finally{P1Clean();}
  }
  // The candidate with sources that lie, are late, limit and fall. It keeps going, and a lie never becomes a price.
  static void ScoutHostile(FakeNet net){
   PublicApi.ResetLimits();try{using(var f=Open(NewFolder())){
    foreach(var x in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer,f.chainTimer})x.Stop();ScoutOn(f,new FakeChain());f.scout.Began=DateTime.UtcNow.AddMinutes(-1);var web=new HostileWeb(5);SpareWeb.Now=web;for(int i=1;i<=60;i++)f.scout.OnChain(DNew(i),DateTime.UtcNow,DateTime.UtcNow);
    string money=State(f);int dex;lock(net.Hits)dex=net.Hits.Values.Sum();for(int i=0;i<60;i++){f.scout.OnChain(DNew(100+i),DateTime.UtcNow,DateTime.UtcNow);foreach(var c in f.scout.All)c.NextFirst=DateTime.MinValue;Wait(f.ScoutQuotes(DateTime.UtcNow));}
    var got=f.scout.All.Where(c=>c.Price.HasValue).ToArray();Check(web.Requests==60&&web.Faults>0,"as consultas continuam depois de cada defeito: "+web.Requests);Check(got.Length>30&&got.All(c=>c.Price==.0012&&c.Liquidity==9000&&c.Pair=="0xa"+c.CA.Substring(3)),"so o que a fonte disse vira cotacao: "+got.Length);Check(f.scout.All.All(c=>c.Price.HasValue||!FoundCase.Is(c.Reference)),"sem preco, sem referencia");
    Check(f.scout.Got("a fonte limitou o candidato")>0&&f.scout.Got("consultas do candidato sem resposta")>0&&f.scoutNotes.Count<=20,"falhas contadas");lock(net.Hits)Check(net.Hits.Values.Sum()==dex,"nada pedido fora do acesso dos estudos");Check(State(f)==money,"a carteira e a mesma");f.closing=true;}
   }finally{P1Clean();}
  }
  sealed class FailAt:ISpareChain {public ISpareChain Inner;public int At;int n;public string Refusal(string s){return Inner.Refusal(s);}public ChainAnswer Read(ChainRequest r){return n++==At?new ChainAnswer{Issue=AskIssue.Transient,Why="falha"}:Inner.Read(r);}public ChainLogs Logs(LogRequest r){return n++==At?new ChainLogs{Issue=AskIssue.Transient,Why="falha"}:Inner.Logs(r);}}

  static void ScoutLoad(FakeNet net){
   net.Pools.Clear();PublicApi.ResetLimits();try{using(var f=Open(NewFolder())){
    f.chainTimer.Stop();ScoutOn(f,new FakeChain());var now=DateTime.UtcNow;f.scout.Began=now.AddHours(-1);var born=now.AddMinutes(-10);for(int i=1;i<=DiscoveryBook.MostOpen;i++){f.scout.OnChain(DNew(i),born,now);if(i%2==0)f.scout.Heard(DCa(i),DPair(i),"pancakeswap","S",1,9000,5,now.AddMinutes(-6),true,false);}
    for(int i=5000;i<9000;i++){f.scout.OnPage(new PageRow{CA=DCa(i),Pair=DPair(i),Created=now},now,TimeSpan.Zero);}Check(f.scout.All.Count==DiscoveryBook.MostOpen,"casos abertos no limite");
    var w=Stopwatch.StartNew();for(int i=0;i<50;i++){f.scout.Pick(now.AddSeconds(i));f.scout.Step(now.AddSeconds(i));}double each=w.Elapsed.TotalMilliseconds/50;w.Restart();f.ScoutSave(now);double save=w.Elapsed.TotalMilliseconds;long size=new FileInfo(Path.Combine(f.folder,"estudos-cadeia","descoberta","andamento.json")).Length;
    Console.WriteLine("  "+DiscoveryBook.MostOpen+" casos abertos: fila e encerramento "+each.ToString("0.00")+" ms, gravar "+save.ToString("0")+" ms, "+size/1024+" KB");Check(each<50&&size<3000000,"tela livre: "+each.ToString("0.0")+" ms, "+size);f.closing=true;}
   }finally{P1Clean();}
  }

  // ---- A day of invented pools, seen by a copy of the rhythm of the scanner and by the real queue of the candidate. It measures the rhythm, never the market.
  internal static string SimulateDiscovery(int seed,double perHour,double indexDelay,double hours,out DiscoverySummary summary){
   var r=new Random(seed);var b=Book0();var pools=new List<KeyValuePair<int,DateTime>>();double at=0;int n=0;while(true){at+=-Math.Log(1-r.NextDouble())*3600/perHour;if(at>=hours*3600)break;pools.Add(new KeyValuePair<int,DateTime>(++n,D0.AddSeconds(at)));}
   var listed=new HashSet<int>();var quoted=new HashSet<int>();DateTime page=DateTime.MinValue,gate=DateTime.MinValue;int read=0,asked=0;
   for(int s=0;s<hours*3600+1800;s++){
    var now=D0.AddSeconds(s);
    if(s%30==0){ // the scanner: 90 s between two requests, 120 s of memory, and an answer from memory that restarts the 90 s
     if((now-gate).TotalSeconds>90.2){if((now-page).TotalSeconds>120){page=now;foreach(var p in pools.Where(p=>p.Value.AddSeconds(indexDelay)<=now).Reverse().Take(20))listed.Add(p.Key);}gate=now.AddSeconds(.3);}
     b.ScanOn.See(now,now,180);foreach(int k in listed.ToArray()){var p=pools[k-1];if((now-p.Value).TotalMinutes<8)b.Heard(DCa(k),DPair(k),"pancakeswap","S",1,9000,(now-p.Value).TotalMinutes,now,true,false);else listed.Remove(k);}
    }
    if(s%60==7){while(read<pools.Count&&pools[read].Value<=now.AddSeconds(-3)){b.OnChain(DNew(pools[read].Key),pools[read].Value,now);read++;}b.ChainOn.See(s<60?D0:now.AddSeconds(-63),now.AddSeconds(-3),5);}
    if(s%20==11){var ask=b.Pick(now);if(ask.Count>0){asked++;b.Asking(ask,now);b.Answered(ask,nobody,DRows(ask.Select(a=>int.Parse(a.Case.CA.Substring(3),NumberStyles.HexNumber)).Where(k=>pools[k-1].Value.AddSeconds(indexDelay)<=now).Select(k=>DToken(k,1,now)).ToArray()),x=>false,now);}}
    if(s%10==0)b.Step(now);
   }
   summary=DiscoverySummary.Of(b);var S=summary;Func<string,double[]> d=k=>S.Delays[k];Func<double?,string> f0=v=>v.HasValue?v.Value.ToString("0"):"-";double[] a1=d("criação até a primeira cotação do scanner"),a2=d("criação até a primeira cotação com o candidato");
   return pools.Count+" pools | scanner "+f0(DiscoverySummary.At(a1,.5))+" / "+f0(DiscoverySummary.At(a1,.95))+" s, cotados "+a1.Length+" | candidato "+f0(DiscoverySummary.At(a2,.5))+" / "+f0(DiscoverySummary.At(a2,.95))+" s, cotados "+a2.Length+" | pedidos do candidato "+asked;
  }
  static void ScoutWorld(){
   foreach(double rate in new[]{60.0,240,480}){DiscoverySummary s;string line=SimulateDiscovery(23,rate,30,3,out s);Console.WriteLine("  "+rate+" pools por hora: "+line+" (mediana / 95%)");
    double now=DiscoverySummary.At(s.Delays["criação até a primeira cotação do scanner"],.5).Value,next=DiscoverySummary.At(s.Delays["criação até a primeira cotação com o candidato"],.5).Value;Check(next<now,"o candidato ve antes na simulacao: "+next+" x "+now);}
   DiscoverySummary full;SimulateDiscovery(23,480,30,3,out full);Check(full.Groups.Single(g=>g.Side==DiscoveryBook.Only).All>0,"com mais de 20 pools por renovacao, a pagina perde pools");
  }

  // Testes.exe --descoberta pasta-da-sessao [atraso do relogio em segundos]: what a real session says about the rhythm of the scanner. Only counts and times come out, never an address.
  internal static int DiscoveryTool(string folder,double late){
   Func<string,IEnumerable<Dictionary<string,string>>> read=name=>{var lines=File.ReadLines(Path.Combine(folder,name+".csv")).ToArray();var head=ToolCells(lines[0].TrimStart('\uFEFF'));return lines.Skip(1).Select(l=>{var v=ToolCells(l);return head.Select((h,i)=>new{h,x=i<v.Length?v[i]:""}).ToDictionary(p=>p.h,p=>p.x);});};
   Func<string,DateTime> time=x=>DateTime.Parse(x,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal);Func<string,double?> num=x=>{double v;return double.TryParse(x,NumberStyles.Float,CultureInfo.InvariantCulture,out v)?(double?)v:null;};
   Action<string,IEnumerable<double>> tell=(name,v)=>{var a=v.ToArray();Console.WriteLine(name+": "+a.Length+" casos, mediana "+DiscoverySummary.At(a,.5)+", 95% "+DiscoverySummary.At(a,.95)+", maior "+DiscoverySummary.At(a,1));};
   var page=read("api_health").Where(x=>x["endpoint"].EndsWith("/bsc/new_pools",StringComparison.Ordinal)).ToArray();var http=page.Where(x=>x["status"].StartsWith("HTTP",StringComparison.Ordinal)).Select(x=>time(x["data_utc"])).ToArray();Console.WriteLine("pagina de pools novos: "+page.Length+" pedidos do scanner, "+http.Length+" baixados, "+page.Count(x=>x["status"].StartsWith("Cache",StringComparison.Ordinal))+" da memoria, "+page.Count(x=>x["status"].StartsWith("Orcamento",StringComparison.Ordinal))+" sem orcamento");tell("intervalo real entre renovacoes (s)",http.Zip(http.Skip(1),(a,b)=>(b-a).TotalSeconds));
   var life=read("token_lifecycle").ToArray();var first=new Dictionary<string,Dictionary<string,string>>();var born=new Dictionary<string,DateTime>();foreach(var x in life){if(!first.ContainsKey(x["ca"]))first[x["ca"]]=x;var age=num(x["idade_min"]);string k=x["ca"]+x["par"].ToLowerInvariant();if(age>0&&!born.ContainsKey(k))born[k]=time(x["cotacao_utc"]).AddMinutes(-age.Value).AddSeconds(-late);}
   var start=time(life[0]["data_utc"]).AddMinutes(7);var seen=first.Values.Where(x=>x["tipo_pool"]=="Pool com liquidez"&&time(x["data_utc"])>=start&&born.ContainsKey(x["ca"]+x["par"].ToLowerInvariant())).Select(x=>new{At=time(x["cotacao_utc"]),Born=born[x["ca"]+x["par"].ToLowerInvariant()]}).Where(x=>(x.At-x.Born).TotalMinutes<60&&x.Born>=start).ToArray();
   tell("criacao ate a primeira cotacao, pools com liquidez criados na sessao (s)",seen.Select(x=>(x.At-x.Born).TotalSeconds));int with=seen.Count(x=>http.Any(h=>(x.At-h).TotalSeconds>=0&&(x.At-h).TotalSeconds<12));Console.WriteLine("vistos junto de uma renovacao da pagina: "+with+" de "+seen.Length);
   // The same pools with the rhythm of the candidate: the chain every 60 s, a quote every 20 s. How long the source takes to list a new pool is not in the records, so it is a supposition.
   if(seen.Length>0)foreach(int listed in new[]{0,30,60,120}){var lead=seen.Select(x=>{var block=x.Born.AddSeconds(3);block=block.AddSeconds((60-(block-start).TotalSeconds%60)%60);var ready=x.Born.AddSeconds(listed);if(ready<block)ready=block;ready=ready.AddSeconds((20-((ready-start).TotalSeconds+13)%20)%20);return new{Lead=Math.Max(0,(x.At-ready).TotalSeconds),Age=(Math.Min((ready-x.Born).TotalSeconds,(x.At-x.Born).TotalSeconds))};}).ToArray();
    Console.WriteLine("simulado, fonte lista o pool "+listed+" s depois de criado: candidato antes em "+lead.Count(l=>l.Lead>0)+" de "+lead.Length);tell("  antecedencia (s)",lead.Select(l=>Math.Round(l.Lead)));tell("  criacao ate a primeira cotacao com o candidato (s)",lead.Select(l=>Math.Round(l.Age)));}
var judged=read("decisions").Select(x=>new{At=time(x["data_utc"]),CA=x["ca"],Kind=Recheck.Of(x["motivo_final"])}).ToArray();foreach(var k in Enum.GetValues(typeof(WaitKind)).Cast<WaitKind>())Console.WriteLine("  "+Recheck.Name(k)+": "+judged.Where(x=>x.Kind==k).Select(x=>x.CA).Distinct().Count()+" tokens");
   int left=0,back=0;var by=judged.GroupBy(x=>x.CA).ToDictionary(g=>g.Key,g=>g.ToArray());var gone=new Dictionary<string,DateTime>();var away=new List<double>();foreach(var x in life){DateTime out_;var at=time(x["data_utc"]);if(x["evento"].StartsWith("Entrou",StringComparison.Ordinal)&&gone.TryGetValue(x["ca"],out out_)){gone.Remove(x["ca"]);back++;away.Add((at-out_).TotalSeconds);}if(!x["evento"].StartsWith("Saiu",StringComparison.Ordinal)||x["tipo_pool"]!="Pool com liquidez"||!by.ContainsKey(x["ca"]))continue;var d=by[x["ca"]].LastOrDefault(j=>j.At<=at.AddSeconds(1));if(d!=null&&Recheck.Passing(d.Kind)){left++;gone[x["ca"]]=at;}}
   Console.WriteLine("saidas do radar com um motivo que pode passar: "+left+", das quais "+back+" voltaram ao radar");tell("tempo fora do radar ate voltar (s)",away);return 0;
  }
  static string[] ToolCells(string line){var list=new List<string>();var b=new StringBuilder();bool q=false;for(int i=0;i<line.Length;i++){char c=line[i];if(q){if(c=='"'){if(i+1<line.Length&&line[i+1]=='"'){b.Append('"');i++;}else q=false;}else b.Append(c);}else if(c=='"')q=true;else if(c==','){list.Add(b.ToString());b.Clear();}else b.Append(c);}list.Add(b.ToString());return list.ToArray();}
 }
}
