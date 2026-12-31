// The experimental execution of front D of round P1. Every token, pool and price is fictitious and nothing leaves the computer.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  static partial void ExecTests(Dictionary<string,Action> to,FakeNet net){
   to["p1 execucao pools"]=ExecPools;to["p1 execucao conta"]=ExecCount;to["p1 execucao lacunas"]=ExecGaps;to["p1 execucao cenarios"]=ExecScenes;to["p1 execucao risco somado"]=ExecJoint;to["p1 execucao tamanho"]=ExecSizeCurve;
   to["p1 execucao leitura da cadeia"]=ExecChainRead;to["p1 execucao medidas"]=ExecMeasures;to["p1 execucao no programa"]=()=>ExecLive(net);to["p1 execucao desligada"]=()=>ExecOff(net);to["p1 execucao carga"]=ExecLoad;
  }
  static bool Near(double a,double b,double part=1e-9){return Math.Abs(a-b)<=part*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));}

  static void ExecPools(){
   // V2, by hand: 100 dollars in a pool of 5000 and 5000 pay 5000*100/5100 tokens. Selling them back returns the same money.
   var p=ExecPool.Of(1,10000,.25,true);double got=p.Out(100);Check(Near(got,5000.0*100/5100)&&Near(p.Price,5100.0/(5000-got)),"V2: "+got);Check(Near(p.Back(got),100)&&Near(p.Price,1),"ida e volta sem taxa nao perde nada");
   // The agent uses the same formula, with the same liquidity.
   foreach(double a in ExecTable.Sizes)Check(Near(ExecPool.Of(2,40000,0).Out(a)*2/a,1-PaperMath.Impact(a,40000)),"mesmo impacto do agente em V2: "+a);
   // A V3 with the depth of the V2 and no limits is a V2.
   var v2=ExecPool.Of(1,10000,.25,true);var v3=ExecPool.V3(1,5000,1e-9,1e9,5000,5000,.25);Check(Near(v2.Out(700),v3.Out(700))&&Near(v2.Price,v3.Price)&&Near(v2.Back(900),v3.Back(900))&&!v3.Beyond,"V3 sem limites igual a V2");
   v3=ExecPool.V3(1,5000,.99,1.01,500,500,1);v3.Out(10);Check(!v3.Beyond,"dentro da faixa");v3.Out(400);Check(v3.Beyond,"fora da faixa lida, avisa");v3=ExecPool.V3(1,5000,.99,1.01,500,500,1);v3.Back(400);Check(v3.Beyond,"tambem na venda");
   Check(ExecPool.V3(1,1e9,.99,1.01,500,500,1).Back(1e6)==500,"um pool V3 nunca paga mais do que tem");
   // A curve quotes with ghosts and pays only with what it holds.
   var c=ExecPool.Curve(800,20,200,30,1);Check(Near(c.Price,.05)&&c.Back(1e9)==20,"a curva so paga o que recebeu");
   // Another price keeps the product; a withdrawal keeps the price.
   foreach(var x in new[]{ExecPool.Of(1,10000,.25,true),ExecPool.V3(1,5000,.5,2,5000,5000,1),ExecPool.Curve(5000,2000,500,3500,1)}){var up=x.At(1.3);Check(Near(up.Price,1.3,1e-7)&&up.Usd>x.Usd&&up.Tokens<x.Tokens&&Near(x.Price,1,1),"preco movido por outros: "+up.Price);var left=x.Left(.05);Check(Near(left.Price,x.Price)&&Near(left.Usd,x.Usd*.05),"retirada mantem o preco");Check(left.Back(500)<x.Copy().Back(500),"e a venda paga menos");}
   foreach(var bad in new[]{ExecPool.Of(null,1,1),ExecPool.Of(1,null,1),ExecPool.Of(0,1,1),ExecPool.Of(1,0,1),ExecPool.Of(1,double.PositiveInfinity,1)})Check(!bad.Ok&&bad.Trust==PoolTrust.Unknown&&bad.Out(5)==0,"sem preco ou liquidez nao ha pool");
   foreach(var x in ChainCosts.All){Check(Chains.Find(x.Chain)!=null&&Chains.Find(x.Chain).Coin==x.Coin,"rede conhecida "+x.Chain);foreach(var f in x.Facts)Check(f.Low<=f.Base&&f.Base<=f.High&&f.Low>=0&&f.Source.Length>5&&new[]{ChainCosts.Declared,ChainCosts.Guess,ChainCosts.Seen}.Contains(f.Nature),"premissa com faixa, natureza e fonte: "+x.Chain+" "+f.Name);}
   Check(ChainCosts.Find("base")==null&&ExecRules.For("base")==null,"rede sem custos conhecidos nao recebe o custo de outra");
  }

  static ExecLeg[] ExecRandom(Random r,out double recorded){
   Func<double,double,double> at=(a,b)=>a+(b-a)*r.NextDouble();double size=at(3,1000),price=Math.Pow(10,at(-9,1)),liq=Math.Pow(10,at(3.5,6)),tax=r.Next(3)==0?0:at(0,12),sellTax=r.Next(3)==0?0:at(0,12),gas=at(0,.3),fee=at(0,1.5),slip=at(0,4);
   var sheet=CostSheet.Buy(size,gas,fee,slip,tax,liq);var legs=new List<ExecLeg>{new ExecLeg{Order=EngineOrder.Of(sheet,price,true,Q0)}};double qty=PaperMath.Buy(size,gas,fee,slip,tax,liq)/price;recorded=-size;int sales=r.Next(1,4);
   for(int i=0;i<sales;i++){double f=i==sales-1?1:at(.2,.8),p=price*Math.Pow(10,at(-1,1)),l=liq*at(.05,2);bool blocked=r.Next(12)==0;var s=CostSheet.Sell(qty*f*p,gas,fee,slip,sellTax,l,blocked);recorded+=PaperMath.Sell(qty*f*p,gas,fee,slip,sellTax,l,blocked);qty*=1-f;
    legs.Add(new ExecLeg{Order=EngineOrder.Of(s,p,false,Q0.AddMinutes(i+1)),Fraction=f,FillPrice=r.Next(2)==0?(double?)(p*at(.8,1.1)):null,Failed=r.Next(3),AheadTokens=r.Next(3)==0?qty*f:0});}
   if(r.Next(2)==0)legs[0].FillPrice=price*at(.95,1.2);legs[0].Failed=r.Next(2);legs[0].Never=r.Next(15)==0;legs[0].AheadUsd=r.Next(3)==0?size:0;return legs.ToArray();
  }
  static void ExecCount(){
   // From the costs that the agent wrote, the first calculation gives exactly what the wallet received, and the parts add up to the whole difference.
   var r=new Random(42);int same=0,partial=0;
   for(int i=0;i<4000;i++){double wallet;var legs=ExecRandom(r,out wallet);var rules=ExecRules.For(ChainCosts.All[i%3].Chain);rules.GasLevel=i%3-1;rules.ProtocolPct=i%2;var x=ExecAccount.Compare(legs,rules,wallet);
    if(!x.Known){Check(false,"operacao "+i+": "+x.Why);break;}bool ok=x.Reconciled&&Near(x.Engine,wallet,1e-7)&&Near(x.Parts.Sum(p=>p.Usd),x.Gap,1e-9)&&!double.IsNaN(x.Net)&&!double.IsNaN(x.Stays)&&x.Parts.Count==7;if(ok)same++;else{Check(false,"operacao "+i+": carteira "+wallet+", recalculo "+x.Engine+", partes "+x.Parts.Sum(p=>p.Usd)+" de "+x.Gap);break;}if(legs.Length>2)partial++;}
   Check(same==4000&&partial>1000,"4.000 operacoes sorteadas batem com a conta do agente: "+same+", com venda parcial "+partial);
   // By hand, without tax, in a V2 with the pool fee of 0.25%: 100 dollars, price 1 to 2, liquidity 20,000 and then the same product.
   var chain=ExecRules.For("bsc",.25);double g=chain.GasUsd,buyIn=(100-g)*(1-.0025),q=10000*buyIn/(10000+buyIn);double pay=q*(1-.0025),y=10000*Math.Sqrt(2),x0=y/2,back=y*pay/(x0+pay)-g-.0000025*461.3;
   var b=EngineOrder.New(true,100,1,20000,0,.06,.8,0);var s0=EngineOrder.New(false,b.Recorded*2,2,20000*Math.Sqrt(2),0,.06,.8,0);var pool=ExecPool.Of(1,20000,.25,true);var one=ExecAccount.Compare(new[]{new ExecLeg{Order=b,Pool=pool,FillPrice=1},new ExecLeg{Order=s0,Pool=pool.At(2),FillPrice=2}},chain,s0.Recorded-100);
   Check(Near(one.Net,back-100,1e-7),"conta feita a mao: "+one.Net+" e "+(back-100));Check(one.Stays>one.Net,"se a compra ficar no pool, a venda recebe o proprio impacto de volta");
   // Tax: 10% of the tokens on each side.
   var tb=EngineOrder.New(true,100,1,1e9,10,0,0,0);var ts=EngineOrder.New(false,tb.Recorded,1,1e9,10,0,0,0);var free=ExecRules.For("bsc",0);free.SwapUsd=0;free.Approve=false;var tax=ExecAccount.Compare(new[]{new ExecLeg{Order=tb},new ExecLeg{Order=ts}},free);Check(Near(tax.Net,-19,1e-4)&&Near(tax.Engine,-19,1e-4),"imposto dos dois lados: "+tax.Net);
   // Failures: gas is paid, and an order that never entered buys nothing.
   var never=ExecAccount.Compare(new[]{new ExecLeg{Order=b,Failed=1,Never=true},new ExecLeg{Order=s0}},chain);Check(never.NoEntry&&Near(never.Net,-g),"compra revertida perde so o gas: "+never.Net);var twice=ExecAccount.Compare(new[]{new ExecLeg{Order=b,Failed=2},new ExecLeg{Order=s0,Failed=1}},chain);Check(Near(twice.Parts[6].Usd,-3*g),"cada tentativa paga: "+twice.Parts[6].Usd);
   // Another wallet in front of this one, in the same pool.
   var alone=ExecAccount.Compare(new[]{new ExecLeg{Order=b,Pool=pool},new ExecLeg{Order=s0,Pool=pool.At(2)}},chain);var after=ExecAccount.Compare(new[]{new ExecLeg{Order=b,Pool=pool,AheadUsd=100},new ExecLeg{Order=s0,Pool=pool.At(2),AheadTokens=98}},chain);Check(after.Net<alone.Net&&Near(after.Parts[5].Usd,after.Net-alone.Net)&&alone.Parts[5].Usd==0,"quem chega depois paga mais: "+after.Parts[5].Usd);
   // Solana: the deposit comes back when the account closes, and is lost when the token cannot leave.
   var sol=ExecRules.For("solana");var sb=EngineOrder.New(true,100,1,1e6,0);var ss=EngineOrder.New(false,sb.Recorded,1,1e6,0);var stuck=EngineOrder.New(false,sb.Recorded,1,1e6,0,.06,.8,1,true);
   var good=ExecAccount.Compare(new[]{new ExecLeg{Order=sb},new ExecLeg{Order=ss}},sol);var lost=ExecAccount.Compare(new[]{new ExecLeg{Order=sb},new ExecLeg{Order=stuck}},sol);Check(Near(lost.Net,-100)&&lost.Engine==-100,"venda bloqueada perde tudo, com o deposito: "+lost.Net);Check(good.Net>-6&&good.Net<-1,"ida e volta em Solana: "+good.Net);
   // What the study of the networks read at the time replaces the premise, and only in a normal network.
   chain.SwapUsd=1;Check(chain.GasUsd==1,"custo lido");chain.GasLevel=1;Check(chain.GasUsd==1,"rede cheia nunca custa menos do que o lido");chain.SwapUsd=.001;Check(Near(chain.GasUsd,.0003*461.3),"e com leitura baixa fica a premissa");chain.GasLevel=-1;Check(chain.GasUsd==.001,"rede vazia nunca custa mais do que o lido");
  }
  static void ExecGaps(){
   var rules=ExecRules.For("bsc");var b=EngineOrder.New(true,5,1,10000,0);var s=EngineOrder.New(false,b.Recorded,1,10000,0);Func<ExecLeg[],ExecRules,string> why=(l,r)=>ExecAccount.Compare(l,r).Why;Func<EngineOrder,Action<EngineOrder>,ExecLeg> bad=(o,f)=>{var c=o.Copy();f(c);return new ExecLeg{Order=c};};var B=new ExecLeg{Order=b};var S=new ExecLeg{Order=s};
   Check(why(new[]{B,S},rules)==null,"completa");Check(why(new[]{B,S},null)!=null&&why(new[]{B},rules)!=null&&why(null,rules)!=null&&why(new[]{S,B},rules)!=null&&why(new[]{B,B},rules)==null||why(new[]{B,new ExecLeg{Order=b.Copy()}},rules)!=null,"sem rede, sem compra ou sem venda");
   foreach(var x in new[]{new[]{B,bad(s,o=>o.Tax=null)},new[]{B,bad(s,o=>o.Liquidity=null)},new[]{B,bad(s,o=>o.Price=0)},new[]{bad(b,o=>o.Tax=null),S},new[]{B,new ExecLeg{Order=s,Pool=new ExecPool()}}}){var r=ExecAccount.Compare(x,rules);Check(!r.Known&&r.Net==0&&r.Parts.Count==0&&r.Why.Length>5,"o que falta tem motivo e nao vira numero: "+r.Why);}
   Check(EngineOrder.Of(null,1,true,Q0)==null&&EngineOrder.Of(new CostSheet{Gross=5},null,true,Q0)==null,"sem custos ou sem preco nao ha ordem");
   // Not measured is neutral: the fixed deviation of the agent stays.
   var none=ExecAccount.Compare(new[]{B,S},rules);Check(none.Parts[2].Usd==0&&none.Measured==0&&none.Trust==PoolTrust.Assumed,"sem medida, a linha do preco fica em zero e a contagem diz isso");
   // The engine reduces the money to zero before it charges everything: the recalculation keeps the zero.
   var tiny=CostSheet.Sell(b.Recorded*.01,.06,.8,1,0,10000,false);var end=ExecAccount.Compare(new[]{B,new ExecLeg{Order=EngineOrder.Of(tiny,.01,false,Q0)}},rules,-5);Check(end.Reconciled&&end.Engine==-5,"venda menor que o gas: "+end.Engine);
   // Drained: written by the agent as a sale of zero, whatever the price was.
   var dry=ExecAccount.Compare(new[]{B,new ExecLeg{Order=EngineOrder.Of(CostSheet.Sell(0,.06,.8,1,0,0,false),1,false,Q0)}},rules,-5);Check(dry.Known&&dry.Reconciled&&Near(dry.Net,-5),"pool vazio perde tudo nas duas contas: "+dry.Net);
   var wrong=ExecAccount.Compare(new[]{B,S},rules,none.Engine+.01);Check(!wrong.Reconciled,"recalculo que nao confere e marcado");
  }
  static void ExecScenes(){
   var rows=ExecTable.Rows().ToArray();Check(rows.Length==5*3*12*8,"tabela completa: "+rows.Length);Check(rows.All(x=>x.Result.Known&&x.Result.Reconciled&&Near(x.Result.Parts.Sum(p=>p.Usd),x.Result.Gap)&&x.Result.Net>=-x.Size-20&&!double.IsNaN(x.Result.Stays)),"todas calculadas, e as partes fecham");
   Func<string,string,double,double,ExecResult> at=(m,s,l,a)=>rows.Single(x=>x.Market.Id==m&&x.Scene.Id==s&&x.Liquidity==l&&x.Size==a).Result;Func<string,string,double,double,double> pct=(m,s,l,a)=>at(m,s,l,a).Net/a*100;
   foreach(var m in ExecMarket.All)foreach(double l in ExecTable.Pools)foreach(double a in ExecTable.Sizes){
    string id=m.Id+" "+l+" "+a;double calm=pct(m.Id,"calmo",l,a);Check(calm<0,"preco parado sempre perde: "+id);Check(pct(m.Id,"bloqueada",l,a)<=-100+1e-9&&pct(m.Id,"vazio",l,a)<=-100+1e-9,"sem venda, perde tudo: "+id);Check(at(m.Id,"nao-entrou",l,a).Net>-5&&at(m.Id,"nao-entrou",l,a).Net<0,"compra revertida perde so o gas: "+id);
    foreach(var worse in new[]{"congestionada","metade","juntas","terminal","fuga"})if(worse!="fuga")Check(pct(m.Id,worse,l,a)<calm,worse+" e pior que o preco parado: "+id);Check(pct(m.Id,"retirada",l,a)<=pct(m.Id,"metade",l,a),"retirar mais nunca ajuda: "+id);if(l>10000)Check(calm>pct(m.Id,"calmo",10000,a),"pool maior custa menos: "+id);
   }
   var text=ExecSizesText();Check(text.Contains("US$ 1.000")&&text.Split('\n').Length>25,"tabela da tela");string to=Environment.GetEnvironmentVariable("BNB_EXECUCAO_CSV");if(!string.IsNullOrEmpty(to))File.WriteAllLines(to,ExecTable.Csv(),new UTF8Encoding(true));Check(ExecTable.Csv().First().Split(',').Length==ExecTable.Csv().Skip(1).First().Split(',').Length,"colunas da tabela");
  }
  static void ExecJoint(){
   Func<string,string,string,double,HeldLot> lot=(w,ca,pair,n)=>new HeldLot{Wallet=w,Chain="bsc",Address=ca,Pair=pair,Dex="pancakeswap",Tokens=n,Cost=n,Price=1,Liquidity=10000,SellTax=0};string other="0x"+new string('9',40);
   var g=JointRisk.Of(new[]{lot("a",CA,PoolA,100),lot("b",CA,PoolA,100),lot("c",CA,PoolB,50),lot("c",other,PoolA,10)});var pool=g.Single(x=>x.Kind==JointRisk.ByPool&&x.Key.Contains(CA)&&x.Key.EndsWith(PoolA.ToLowerInvariant(),StringComparison.OrdinalIgnoreCase));var token=g.Single(x=>x.Kind==JointRisk.ByAsset&&x.Key.Contains(CA));var all=g[0];
   Check(all.Kind==JointRisk.All&&all.Lots==4&&all.Wallets==3&&all.Cost==260,"total");Check(pool.Wallets==2&&token.Wallets==3&&token.Lots==3,"o mesmo token em tres carteiras e um risco so");
   double tokens=5000,usd=5000,together=0;foreach(double q in new double[]{100,100}){double paid=usd*q*.9975/(tokens+q*.9975);tokens+=q;usd-=paid;together+=paid;}
   // The formula of the contract, one sale after the other: the fee of the first one stays in the pool.
   Check(Near(pool.Joined.Value,together,1e-9)&&pool.Alone>pool.Joined&&pool.Crowding>0,"vender junto paga menos: "+pool.Alone+" e "+pool.Joined);
   var gap=lot("d",CA,PoolA,5);gap.Price=null;g=JointRisk.Of(new[]{lot("a",CA,PoolA,100),gap});Check(g.All(x=>!x.Alone.HasValue&&!x.Joined.HasValue&&x.Unpriced==1),"uma parte sem preco deixa a soma desconhecida, e nao menor");
   var dry=lot("a",CA,PoolA,100);dry.Liquidity=0;Check(JointRisk.Of(new[]{dry})[0].Alone==0&&JointRisk.Of(null).Count==0,"pool vazio vale zero, e isso e conhecido");
   Check(JointRisk.Of(new[]{lot("a","x",PoolA,1),new HeldLot{Wallet="a",Chain="solana",Address="x",Pair=PoolA,Tokens=1,Cost=1}}).Count(x=>x.Kind==JointRisk.ByAsset)==2,"a rede faz parte do ativo");
  }
  static void ExecSizeCurve(){
   var pool=ExecPool.Of(1,50000,.25,true);var rules=ExecRules.For("bsc",.25);var c=ExecTable.Sizes.Select(a=>SizeCurve.At(pool,rules,a,0,0)).ToArray();Check(c.All(x=>x!=null&&x.CostPct>0&&x.StaysPct<=x.CostPct+1e-9)&&c[7].CostPct>c[2].CostPct,"curva de custo: "+string.Join(" ",c.Select(x=>x.CostPct.ToString("0.00"))));
   double? most=SizeCurve.Largest(pool,rules,2,0,0);Check(most>5&&Near(SizeCurve.At(pool,rules,most.Value,0,0).CostPct,2,1e-6),"maior tamanho com custo de ate 2%: "+most);Check(SizeCurve.Largest(pool,rules,.1,0,0)==null,"nenhum tamanho serve");Check(SizeCurve.Largest(ExecPool.Of(1,null,1),rules,5,0,0)==null&&SizeCurve.At(null,rules,5,0,0)==null,"sem pool nao ha tamanho");
  }

  static void ExecChainRead(){
   try{
    foreach(bool v3 in new[]{false,true}){
     PoolReader.Reset();var pool=new RugPool{V3=v3,Quote=v3?RugPool.Wbnb:RugPool.Usdt,Tokens=1e6,Paid=v3?100:50000,Active=20000};SpareChain.Now=pool.Chain;pool.Chain.Head=1000;if(v3)pool.More[pool.Pair+"0xd0c93a7c"]=RugPool.Words(50);
     long? block;DateTime? at;string why;var p=ExecReader.Read(new AssetKey(pool.Ca,pool.Pair,"pancakeswap"),StudyPriority.Normal,out block,out at,out why);Check(p!=null&&p.Ok&&p.Trust==PoolTrust.Read&&block==1000&&at.HasValue,"pool lido: "+why);if(p==null)continue;
     double price=v3?100*600/1e6:.05;Check(Near(p.Price,price,1e-6),"preco em dolar: "+p.Price+" esperado "+price);Check(Near(p.Usd,v3?60000:50000,1e-6)&&Near(p.Tokens,1e6,1e-6)&&Near(p.Fee,.0025),"reservas e taxa: "+p.Usd+" "+p.Tokens+" "+p.Fee);
     // Depth of a V3: sqrt(tokens*quote) with the units of each one, in dollars.
     if(v3){Check(Near(p.Depth,20000*Math.Sqrt(600),1e-6)&&p.Low<p.Root*1.0001&&p.High>p.Low&&Near(p.High/p.Low,Math.Pow(1.0001,25),1e-6),"profundidade e faixa: "+p.Depth+" "+p.Low+" "+p.Root+" "+p.High);var small=p.Copy();Check(Near(small.Out(10)*price/10,1,1e-3),"uma troca pequena paga o preco do pool");}
     pool.Chain.Fail=AskIssue.Transient;Check(ExecReader.Read(new AssetKey(pool.Ca,pool.Pair,"pancakeswap"),StudyPriority.Normal,out block,out at,out why)==null&&why!=null,"falha tem motivo, e nao ha pool");
    }
    PoolReader.Reset();var odd=new RugPool{Quote="0x"+new string('8',40)};SpareChain.Now=odd.Chain;long? n;DateTime? t;string w;Check(ExecReader.Read(new AssetKey(odd.Ca,odd.Pair,"pancakeswap"),StudyPriority.Normal,out n,out t,out w)==null&&w.Contains("valor"),"moeda sem valor conhecido: "+w);
   }finally{P1Clean();}
  }
  static Moment ExecMoment(MomentKind kind,double price,double second,Photo photo=Photo.New,string pair=null){
   var t=Quote(pair??PoolA,price);t.Photo=photo;t.Seen=Q0.AddSeconds(second);return new Moment{Kind=kind,At=t.Seen,Address=CA,Pair=pair??PoolA,Dex=Dex,Price=price,Wallet=W,Token=t};
  }
  static void ExecMeasures(){
   string dir=NewFolder();try{
    MarketFeed.Reset();var s=new ExecStudy(dir);var trade=new Trade{Side=Ledger.Purchase,Address=CA,PositionId="p1",Time=Q0.AddTicks(37000),Amount=5};Func<ExecFill,Trade> find=f=>trade;
    s.Hear(ExecMoment(MomentKind.Entry,1,0));s.Hear(ExecMoment(MomentKind.Quote,1.1,1));s.Hear(ExecMoment(MomentKind.Quote,1.2,4,Photo.Repeated));s.Hear(ExecMoment(MomentKind.Quote,9,5,Photo.New,PoolB));s.Hear(ExecMoment(MomentKind.Quote,1.3,6));s.Hear(ExecMoment(MomentKind.Quote,1.4,7));
    Check(s.Close(Q0.AddSeconds(10),find).Count==0&&s.Open==1,"espera o fim da janela");var done=s.Close(Q0.AddSeconds(18),find).Single();Check(done.Key.Fill==1.3&&done.Key.After==6&&done.Key.Why==null&&s.Open==0,"primeiro preco novo do mesmo pool depois da espera: "+done.Key.Fill);
    trade=new Trade{Side=Ledger.Sale,Address=CA,PositionId="p1",Time=Q0.AddSeconds(30),OutcomePnl=1};s.Hear(ExecMoment(MomentKind.Exit,2,30));s.Hear(ExecMoment(MomentKind.Quote,2.5,48));done=s.Close(Q0.AddSeconds(50),find).Single();Check(!done.Key.Fill.HasValue&&done.Key.Why.Contains("nenhum preço novo"),"preco tardio nao e preco da ordem: "+done.Key.Why);
    s.Hear(ExecMoment(MomentKind.Exit,2,60));Check(s.Close(Q0.AddSeconds(90),f=>null).Count==0&&s.Orphans==1,"ordem sem operacao na carteira nao vira medida");
    var again=new ExecStudy(dir);File.AppendAllText(Directory.GetFiles(dir,ExecStudy.Files).Single(),"{\"Key\":\"cortada");again.Load();string key=ExecFill.KeyOf(new Trade{Side=Ledger.Purchase,Address=CA,PositionId="p1",Time=Q0.AddMilliseconds(3)});Check(again.Count==2&&again.Damaged==1&&again.Of(key).Fill==1.3,"depois de reabrir, as medidas voltam, com a hora em milissegundos: "+again.Count);
    // Limits: the queue, and what is kept.
    for(int i=0;i<ExecStudy.Waiting+5;i++)s.Hear(ExecMoment(MomentKind.Entry,1,100));Check(s.Open==ExecStudy.Waiting&&s.Lost==5,"fila com limite, e a perda e contada");s.Close(Q0.AddSeconds(200),f=>null);
    // The cost of the network is the one known at the order, and never a later one.
    MarketFeed.Cost(new NetworkCost{Chain="bsc",KnownAt=Q0.AddSeconds(300),SwapUsd=.01,NativeUsd=700,Source="teste"});s.Hear(ExecMoment(MomentKind.Entry,1,299));s.Hear(ExecMoment(MomentKind.Entry,1,301));var c=s.Close(Q0.AddSeconds(330),f=>trade);Check(!c[0].Key.CoinUsd.HasValue&&c[1].Key.CoinUsd==700&&c[1].Key.SwapUsd==.01,"custo lido depois da ordem nao entra nela");
    // Reserves read after the order: they give the pool and the price. Reserves of another moment are not used.
    PoolReader.Reset();var pool=new RugPool{Ca=CA,Pair=PoolA,Tokens=1000,Paid=1100};pool.Chain.Start=Q0;pool.Chain.BlockSeconds=1;SpareChain.Now=pool.Chain;foreach(int head in new[]{505,900}){pool.Chain.Head=head;s.Hear(ExecMoment(MomentKind.Entry,1,500));Check(s.NextPool(Q0.AddSeconds(501))==null,"antes da espera nao pergunta");var f=s.NextPool(Q0.AddSeconds(503));s.ReadPool(f);
     if(head==505)Check(f.Pool!=null&&f.Fill>1.09&&f.Fill<1.11&&f.After==5&&f.Source=="BNB Chain","preco e reservas da cadeia: "+f.Fill+" "+f.PoolWhy);else Check(f.Pool==null&&!f.Fill.HasValue&&f.PoolWhy.Contains("outro momento"),"reservas atrasadas ficam de fora: "+f.PoolWhy);s.Close(Q0.AddSeconds(560),x=>trade);}
   }finally{P1Clean();Directory.Delete(dir,true);}
  }

  static MainForm ExecOpen(string dir,bool on){var f=Quiet(dir);Studies.Use(new Dictionary<string,bool>{{StudiesP1.Fills,on},{StudiesP1.FillsChain,on}});if(on)f.ExecRead(true);return f;}
  // The same session with the study off and on: buy in two wallets, a partial sale and a final one.
  static string ExecSession(MainForm f){
   var t0=Safe(Quote(PoolA,1));f.tokens[CA]=t0;f.ChainStudiesTick(DateTime.UtcNow);f.TrackQuotes(new[]{t0},"Monitor");foreach(string w in new[]{f.books.Keys.First(),f.books.Keys.Skip(1).First()}){f.book=f.books[w];Check(f.BuyCore(t0,5,"teste",null,"Momentum"),"compra em "+w);}
   f.book=f.books[f.books.Keys.First()];var up=Safe(Quote(PoolA,1.5));f.tokens[CA]=up;f.TrackQuotes(new[]{up},"Monitor");f.SellCore(f.book.Positions[0],up,.5,"parcial",true);Thread.Sleep(5);var down=Safe(Quote(PoolA,1.2,30000));f.tokens[CA]=down;f.TrackQuotes(new[]{down},"Monitor");f.SellCore(f.book.Positions[0],down,1,"final",true);return State(f);
  }
  static void ExecLive(FakeNet net){
   string dir=NewFolder(),logs=NewFolder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(logs,"registros"));
   try{
    string off;using(var f=ExecOpen(NewFolder(),false))off=ExecSession(f);P1Clean();string id;int calls=net.Count("");
    using(var f=ExecOpen(dir,true)){
     Check(ExecSession(f)==off,"a carteira e identica com o estudo ligado");Check(f.exec.Open==4,"quatro ordens ouvidas: "+f.exec.Open);var late=DateTime.UtcNow.AddSeconds(4);var q=Quote(PoolA,1.19,30000);q.Seen=late;f.TrackQuotes(new[]{q},"Monitor");Check(q.Photo==Photo.New,"a cotacao passa pelo caminho do programa, que so a classifica depois de avisar os estudos");
     f.ChainStudiesTick(DateTime.UtcNow.AddSeconds(40));Check(f.exec.Open==0&&f.exec.Count==4&&f.exec.Fault==null,"medidas guardadas: "+f.exec.Count);id=f.book.History.Last().PositionId;var o=ExecBook.Of(id);
     Check(o!=null&&o.Result.Known&&o.Result.Reconciled&&o.Result.Legs==3&&o.Result.Measured==3,"operacao comparada: "+(o==null?"nenhuma":o.Result.Why+" "+o.Result.Engine+" "+o.Result.Recorded+" "+o.Result.Measured));Check(Near(o.Result.Parts.Sum(p=>p.Usd),o.Result.Gap)&&Near(o.Result.Engine,f.book.History.Last().OutcomePnl.Value,1e-9),"a conta do agente e a da carteira: "+o.Result.Engine);
     Check(o.Hard.Net<o.Result.Net&&o.Slipped,"rede cheia e pior, e a compra passou do desvio");Check(ExecBook.Of("outra")==null&&f.ExecOps().Count==1,"a posicao aberta nao tem resultado");
     DiagnosticsLog.Close();var rows=LogLines(Path.Combine(logs,"registros"),"execucao_simulada");Check(rows.Length==2&&rows[0].Contains("id_posicao,carteira,ca,par,cenario,resultado_motor_usd,resultado_simulado_usd")&&rows[1].Contains(id),"uma linha por operacao no registro: "+rows.Length);
     var held=f.ExecExposure(DateTime.UtcNow);Check(held.Count==4&&held[0].Wallets==1&&held[0].Alone>0,"posicao aberta no risco somado: "+held.Count);string text=f.ExecText(DateTime.UtcNow);Check(text.Contains("PnL experimental")&&text.Contains("RISCO SOMADO")&&text.Contains("Amostra pequena")&&!text.Contains("NaN"),"texto da tela");
     Check(f.roundPages.Any(p=>p.Title=="Execução"),"tela em Experimentos");string stage=NewFolder();f.ExportChainStudies(stage);var csv=File.ReadAllLines(Directory.GetFiles(stage,"execucao_simulada.csv",SearchOption.AllDirectories).Single());Check(csv.Length==2&&csv[0]==ExecStudy.Header&&csv[1].Contains(id),"exportacao");Check(!File.ReadAllText(Directory.GetFiles(stage,"execucao_simulada.txt",SearchOption.AllDirectories).Single()).Contains(dir),"sem caminho do computador");Directory.Delete(stage,true);
     Check(net.Count("")==calls,"nenhuma consulta");var ear=Moments.Listeners.Single(x=>x.Study==ExecListener);Check(!ear.Out&&ear.Faults==0&&ear.Ms/ear.Total<1,"ouvir custa menos de 1 ms");f.closing=true;f.CloseChainStudies();Check(ExecBook.Of(id)==null,"fechado, nao responde");
    }
    P1Clean();using(var f=ExecOpen(dir,true)){var o=ExecBook.Of(id);Check(o!=null&&o.Result.Measured==3&&o.Result.Reconciled,"depois de reabrir, a mesma comparacao: "+(o==null?"nenhuma":""+o.Result.Measured));f.closing=true;}
   }finally{DiagnosticsLog.Close();P1Clean();}
  }
  // The most that the study keeps: 5,000 measures and 2,500 operations in four wallets.
  static void ExecLoad(){
   string dir=NewFolder();try{
    var r=new Random(7);var books=new Dictionary<string,Book>();var lines=new List<string>();var js=new System.Web.Script.Serialization.JavaScriptSerializer();
    for(int w=0;w<4;w++){var b=new Book();books["c"+w]=b;for(int i=0;i<625;i++){string ca="0x"+(i%200).ToString("x").PadLeft(40,'0');double q=PaperMath.Buy(5,.06,.8,1,1,40000);var at=Q0.AddMinutes(i*10);var c1=CostSheet.Buy(5,.06,.8,1,1,40000);double p=.5+r.NextDouble();var c2=CostSheet.Sell(q*p,.06,.8,1,1,40000,false);
     b.History.Add(new Trade{Side=Ledger.Purchase,Address=ca,Pair=PoolA,PositionId=w+"-"+i,Time=at,Amount=5,Costs=c1,FillPrice=1});b.History.Add(new Trade{Side=Ledger.Sale,Address=ca,Pair=PoolA,PositionId=w+"-"+i,Time=at.AddMinutes(5),Amount=c2.Net,Costs=c2,FillPrice=p,OutcomePnl=c2.Net-5});}
     foreach(var t in b.History)lines.Add(js.Serialize(new ExecFill{Key=ExecFill.KeyOf(t),Ca=t.Address,Pair=t.Pair,Dex=Dex,At=History.Text(t.Time),Price=t.FillPrice.Value,Fill=t.FillPrice*1.01,After=5,Buy=t.Side==Ledger.Purchase,Pool=ExecPool.Of(t.FillPrice,40000,.25,true)}));}
    string path=Path.Combine(dir,"medidas-203001.ndjson");File.WriteAllLines(path,lines);var watch=System.Diagnostics.Stopwatch.StartNew();long before=GC.GetTotalMemory(true);var s=new ExecStudy(dir);s.Load();double load=watch.Elapsed.TotalMilliseconds;long memory=GC.GetTotalMemory(true)-before;watch.Restart();var ops=s.Operations(books);double all=watch.Elapsed.TotalMilliseconds;
    Console.WriteLine("       execucao: "+lines.Count+" medidas em "+new FileInfo(path).Length/1024+" KB, leitura "+load.ToString("0")+" ms, memoria "+memory/1024+" KB, "+ops.Count+" operacoes em "+all.ToString("0")+" ms");
    Check(s.Count==ExecStudy.Kept&&ops.Count==2500&&ops.All(o=>o.Result.Known&&o.Result.Reconciled&&o.Result.Measured==2),"tudo comparado");Check(memory<20000000&&all<3000&&load<8000,"dentro do esperado");
   }finally{Directory.Delete(dir,true);}
  }
  static void ExecOff(FakeNet net){
   try{using(var f=ExecOpen(NewFolder(),false)){ExecSession(f);Check(!Moments.Listeners.Any(x=>x.Study==ExecListener)&&f.exec.Open==0&&f.exec.Count==0,"desligado, nao ouve");Check(ExecBook.Of(f.book.History.Last().PositionId)==null&&!f.ChainReports().Any(r=>r.Front=="P1-D"),"desligado, nao responde e nao tem relatorio");Check(f.ExecText(DateTime.UtcNow).StartsWith("Desligado",StringComparison.Ordinal),"a tela diz que esta desligado");string stage=NewFolder();f.ExecExport(stage);Check(Directory.GetFiles(stage).Length==0,"nada exportado");Directory.Delete(stage,true);
     Studies.Use(new Dictionary<string,bool>{{StudiesP1.Fills,true}});f.ExecRead(true);f.ChainStudiesTick(DateTime.UtcNow);Check(f.ExecOps().Count==1&&f.ExecOps()[0].Result.Reconciled&&f.ExecOps()[0].Result.Measured==0,"ligado depois, compara o que a carteira ja tinha, sem inventar medidas");Studies.Use(null);f.ChainStudiesTick(DateTime.UtcNow);Check(!Moments.Listeners.Any(x=>x.Study==ExecListener),"desligado de novo, para de ouvir");f.closing=true;}
   }finally{P1Clean();}
  }
 }
}
