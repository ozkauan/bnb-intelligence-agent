// Comparacao entre versoes: as mesmas entradas, com semente fixa, passam pelo motor e o resultado vai para um arquivo.
// O arquivo so usa membros que ja existiam na build 520, para compilar com o codigo das duas. Arquivos iguais = mesmas decisoes.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // A token with any combination of present, absent and extreme fields. Ages are far from every limit, so the clock does not matter.
  internal static Token Random521(Random r,int i){
   var now=DateTime.UtcNow;Func<double,bool> odd=p=>r.NextDouble()<p;Func<double[],double> of=a=>a[r.Next(a.Length)];string hex=i.ToString("x").PadLeft(8,'0');bool good=odd(.55);
   var t=new Token{Address="0x"+hex+new string('1',32),Pair=odd(.05)?null:odd(.05)?"0x"+new string('a',64):"0x"+hex+new string('2',32),Symbol="R"+i,Name=odd(.2)?"AI cat "+i:"Token "+i,Source="DEX Screener (publico)",Dex=odd(.1)?"uniswap":odd(.08)?"four-meme":"pancakeswap",Narrative="Nao classificado",
    Price=odd(.03)?(double?)null:odd(.02)?0:of(new[]{.00001,.2,3.5}),Liquidity=odd(.05)?(double?)null:good?of(new double[]{12000,30000,90000}):of(new double[]{0,900,4000,9000,20000}),Volume=odd(.05)?(double?)null:good?of(new double[]{9000,30000}):of(new double[]{0,300,2500,9000}),Change=odd(.05)?(double?)null:good?of(new[]{3.0,14,40}):of(new[]{-20.0,0,5}),Buys=odd(.04)?(int?)null:good?90:r.Next(0,40),Sells=odd(.04)?(int?)null:good?30:r.Next(0,40),MC=odd(.06)?(double?)null:good?of(new double[]{90000,300000}):of(new double[]{0,4000,60000,9e6}),Age=odd(.04)?(double?)null:good?of(new double[]{60,400,1500}):of(new double[]{-5,1,20,90000}),Seen=odd(.04)?now.AddMinutes(-10):odd(.04)?now.AddSeconds(-70):now};
   if(odd(.88)){
    t.SecuritySeen=odd(.07)?now.AddMinutes(-20):now;Func<double,int?> flag=p=>odd(.03)?(int?)null:odd(p)?1:0;t.Honey=flag(.03);t.Mint=flag(.04);t.Blacklist=flag(.04);t.CannotSell=flag(.03);t.BuyTax=odd(.04)?(double?)null:odd(.05)?of(new double[]{-1,7,60}):of(new double[]{0,1,3});t.SellTax=odd(.04)?(double?)null:odd(.05)?of(new double[]{-2,8,70}):of(new double[]{0,1,3});
    t.Top=odd(.15)?(double?)null:odd(.15)?of(new[]{55,99.0}):of(new[]{12,30.0});t.Dev=odd(.08)?(double?)null:odd(.12)?of(new[]{100,40,-3.0}):of(new[]{0,2,6.0});t.Holders=odd(.1)?(int?)null:odd(.1)?r.Next(0,3):r.Next(50,5000);t.OwnerRisks=odd(.04)?"hidden_owner":"";t.OwnerMissing=odd(.04)?"selfdestruct":"";t.Creator="0x"+new string('3',40);t.SecurityFields=odd(.05)?"proxy=0":"proxy=1";if(odd(.04))t.SecurityIssue="Timeout";
   }else if(odd(.4))t.SecurityIssue="HTTP 500";
   if(odd(.85))t.Permission=new PermissionProof{Address=t.Address,Seen=odd(.05)?now.AddMinutes(-20):now,HasCode=!odd(.05),NoCode=false,Paused=odd(.04)?true:odd(.3)?(bool?)null:false,Proxy=odd(.08),Issue="Leitura completa"};if(odd(.02)&&t.Permission!=null){t.Permission.HasCode=false;t.Permission.NoCode=true;}
   if(odd(.5)&&t.SecuritySeen!=DateTime.MinValue)t.HolderVerified=new HolderProof{Address=t.Address,Pair=t.Pair,Dex=t.Dex,CreatorAddress=t.Creator,Seen=now,State=odd(.15)?"ND / divergencia":"Verificado",Issue=odd(.5)?"Saldo divergente entre nos":"Tempo esgotado",Block="0x10",Top=t.Top.HasValue&&odd(.8)?t.Top+1:of(new[]{20.0,60}),CreatorBalance=odd(.8)?t.Dev:0,OtherContracts=odd(.1)?60:3};
   if(odd(.8)){t.ChartSeen=now;t.ChartPair=t.Pair;t.CandleCount=odd(.1)?6:40;t.Structure=odd(.15)?"Baixa LH/LL":odd(.5)?"Alta HH/HL":"Lateral / indefinida";t.Uniformity=odd(.06)?.01:.5;t.VolumeRatio=odd(.2)?.4:1.5;t.ChartEvidence="GeckoTerminal OHLCV";}
   if(odd(.8)){t.ChainSeen=now;t.ChainEvidence="amostra";t.TransferEvents=odd(.1)?3:40;t.RecentRecipients=odd(.1)?4:30;t.PeakBlockRecipients=odd(.08)?12:3;t.PeakBlockShare=odd(.08)?70:12;t.CreatorRecipients=2;t.CreatorOverlap=odd(.08)?40:3;t.MultiRecipientTx=0;t.RepeatedRecipientShare=odd(.05)?80:5;}
   if(odd(.3)){t.MigrationSeen=now;t.Migrated=odd(.6);}if(odd(.4))t.VolumeGrowth=odd(.5)?30:-20;
   if(odd(.75)){double p=t.Price??1;t.ConfirmedPrice=new PriceProof{Address=t.Address,Pair=t.Pair,Dex=t.Dex,Seen=now,PrimarySeen=now,Primary=p,Secondary=odd(.1)?p*1.5:p*1.01,PrimaryLiq=t.Liquidity,SecondaryLiq=t.Liquidity,State=odd(.1)?"Divergencia entre fontes":"Preco corroborado (bruto)"};}
   return t;
  }
  // What runs beside the engine while the decisions are taken. Null in the comparison of two versions.
  internal static Action<MainForm,Token> Beside;
  internal static int Decisions(string file){
   var inv=CultureInfo.InvariantCulture;Func<double?,string> d=v=>v.HasValue?v.Value.ToString("R",inv):"nulo";string data=NewFolder();
   using(var w=new StreamWriter(file))using(var f=Open(data)){
    var r=new Random(521);string[] wallets=ProfileNames.Concat(new[]{PortfolioRules.Shared}).ToArray();var tally=new Dictionary<string,int>();
    // 1. The answer of every rule for 12000 tokens in four wallets.
    for(int i=0;i<12000;i++){var t=Random521(r,i);if(Beside!=null)Beside(f,t);w.WriteLine("T"+i+"|"+d(t.EffectiveTop)+"|"+d(t.EffectiveBuyTax)+"|"+d(t.EffectiveSellTax)+"|"+t.EffectiveHoney+"|"+t.Opportunity.ToString("R",inv)+"|"+d(t.Risk)+"|"+t.DataCoverage+"|"+t.Blocked);
     foreach(var name in wallets)f.ViewBook(name,()=>{string all=f.Reject(t);int n;tally.TryGetValue(all??"aprovado",out n);tally[all??"aprovado"]=n+1;w.WriteLine(" "+name+"|"+(all??"-")+"|"+(f.MarketPrefilter(t)??"-")+"|"+(f.SecurityGate(t)??"-")+"|"+(PaperProfile.RpcWait(t)??"-")+"|"+(f.ChartGate(t)??"-")+"|"+(f.BscGate(t)??"-")+"|"+(f.SetupGate(t)??"-")+"|"+(MultiEvidence.QuoteGate(t)??"-")+"|"+f.Strategy(t)+"|"+f.HolderCandidateReady(t));});}
    // 2. The money formulas.
    for(int i=0;i<20000;i++){double a=r.NextDouble()*200,gas=r.NextDouble()*.5,fee=r.NextDouble()*2,slip=r.NextDouble()*5;double? tax=r.Next(20)==0?(double?)null:r.NextDouble()*30,liq=r.Next(20)==0?(double?)null:Math.Pow(10,2+r.NextDouble()*4);w.WriteLine("M"+i+"|"+PaperMath.Buy(a,gas,fee,slip,tax,liq).ToString("R",inv)+"|"+PaperMath.Sell(a,gas,fee,slip,tax,liq,r.Next(30)==0).ToString("R",inv));}
    // 3. Purchases, sales, partial exits and stops in every wallet, with the same prices.
    var pools=Enumerable.Range(0,6).Select(i=>{var t=Safe(Quote("0x"+new string((char)('a'+i),40),1+i));t.Address=t.Permission.Address="0x"+new string((char)('4'+i),40);t.Symbol="P"+i;return t;}).ToArray();f.exitSwitch.Checked=true;
    for(int step=0;step<400;step++){
     for(int k=0;k<pools.Length;k++){var t=pools[k]=pools[k].Copy();t.Price=Math.Max(.05,t.Price.Value*Math.Exp((r.NextDouble()-.5)*.35));t.Liquidity=r.Next(25)==0?6000:40000;t.Seen=t.SecuritySeen=DateTime.UtcNow;t.Permission.Seen=DateTime.UtcNow;f.tokens[t.Address]=t;}f.TrackQuotes(pools,"teste");if(Beside!=null)foreach(var t in pools)Beside(f,t);
     foreach(var name in wallets.Concat(new[]{Manual_})){int pick=r.Next(pools.Length),size=1+r.Next(4);bool sell=r.Next(9)==0;f.InBook(name,()=>{var t=pools[pick];string setup=name==Manual_?null:"Momentum";bool bought=f.book.Positions.Count<3&&f.BuyCore(t,size,"comparacao",null,setup);if(sell&&f.book.Positions.Count>0){var p=f.book.Positions[0];Token now;if(f.tokens.TryGetValue(p.Address,out now))f.SellCore(p,now,r.Next(2)==0?.5:1,"venda",true);}
      w.WriteLine("S"+step+"|"+name+"|"+bought+"|"+(f.RiskStop()??"-"));f.ManageExits();
      w.WriteLine("  "+f.book.Cash.ToString("R",inv)+"|"+string.Join(";",f.book.Positions.Select(p=>p.Symbol+" "+p.Qty.ToString("R",inv)+" "+p.Cost.ToString("R",inv)+" "+p.Proceeds.ToString("R",inv)+" "+p.PeakPnl.ToString("R",inv)+" "+p.Partial))+"|"+f.book.History.Count+"|"+(f.book.History.Count==0?"":d(f.book.History.Last().Pnl)+" "+f.book.History.Last().Thesis));});}
    }
    w.WriteLine("CHAVE "+f.ReplayKey());foreach(var x in tally.OrderBy(x=>x.Key,StringComparer.Ordinal))w.WriteLine("SOMA "+x.Key+" "+x.Value);
    Console.WriteLine("decisoes: 12000 tokens em "+wallets.Length+" carteiras, "+tally.Count+" respostas diferentes, "+(tally.ContainsKey("aprovado")?tally["aprovado"]:0)+" aprovacoes, "+f.books.Values.Sum(b=>b.History.Count)+" operacoes");f.closing=true;
   }Directory.Delete(data,true);return 0;
  }
 }
}
