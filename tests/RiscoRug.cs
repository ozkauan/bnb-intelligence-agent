using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // A synthetic pool with its LP, its positions and its trades, on the fake chain. Every contract, wallet, amount and time is fictitious.
 public sealed class RugPool {
  public const double Unit=1e18;public const string Wbnb="0xbb4cdb9cbd36b01bd1cbaebf2de08d9173bc095c",Usdt="0x55d398326f99059ff775485246999027b3197955",FactoryV2="0xca143ce32fe78f1f7019d7d551a6402fc5350c73",FactoryV3="0x0bfbcf9fa4f9c56b0f40a671ad40e0805a091865";
  public readonly FakeChain Chain=new FakeChain();public string Ca="0x"+new string('1',40),Pair="0x"+new string('a',40),Quote=Usdt;public bool V3,WrongFactory,NoPair;public double Tokens=1e6,Paid=50000,Bnb=600;
  // LP token of V2: balance by owner, changed at blocks. Each entry = block, owner, new balance.
  public double Supply=1000;public readonly Dictionary<string,double> Lp=new Dictionary<string,double>();public readonly Dictionary<string,object> More=new Dictionary<string,object>();public readonly HashSet<string> Contracts=new HashSet<string>();public readonly Dictionary<string,string> From=new Dictionary<string,string>();
  public double Active;public bool NoPositions;public const string Managers="0x46a15b0b27311cedf172ab29e4f4766fbe7f4364";int index;
  public RugPool(){Chain.Answer=Answer;}
  public static string Who(int n){return "0x"+n.ToString("x").PadLeft(40,'c');}
  public static string Word(double x){var b=new char[64];for(int i=63;i>=0;i--){double q=Math.Floor(x/16);b[i]="0123456789abcdef"[(int)(x-q*16)];x=q;}return new string(b);}
  public static string Minus(double x){var a=Word(x-1);return new string(a.Select(c=>"fedcba9876543210"[Convert.ToInt32(c.ToString(),16)]).ToArray());}
  public static string Words(params double[] v){return "0x"+string.Concat(v.Select(x=>x<0?Minus(-x):Word(x)));}
  static string A(string address){return "0x"+ChainWord.Pad(address);}
  object Answer(ChainAsk ask,long block){
   if(ask.Method=="eth_getTransactionByHash"){string w;return From.TryGetValue((string)ask.Args[0],out w)?new Dictionary<string,object>{{"from",w}}:null;}
   if(ask.Method=="eth_getCode")return Contracts.Contains((string)ask.Args[0])?"0x6001":"0x";object more;
   if(ask.Method!="eth_call")return More.TryGetValue(ask.Method+(string)ask.Args[0],out more)?more:null;
   var call=(Dictionary<string,object>)ask.Args[0];string to=((string)call["to"]).ToLowerInvariant(),data=(string)call["data"],f=data.Substring(0,10);if(More.TryGetValue(to+data,out more))return more;
   if(to==PublicApi.BnbDollarPool&&f=="0x0902f1ac")return Words(Bnb*1e6*Unit,1e6*Unit,0);if(f=="0x313ce567")return Words(18);
   if((to==FactoryV2||to==FactoryV3)&&!NoPair)return A(WrongFactory?Who(77):Pair);
   if(to==Quote&&f=="0x70a08231")return Words(Paid*Unit);
   if(to==Ca&&f=="0x70a08231")return Words(Tokens*Unit);if(to==Ca&&f=="0x18160ddd")return Words(1e9*Unit);
   if(to==Managers&&NoPositions)return null;double held;if(f=="0x1f2a1d2f"||f=="0xe3676f88")return Words(0);
   if(to!=Pair)return null;
   switch(f){
    case "0x0dfe1681":return A(Ca);case "0xd21220a7":return A(Quote);case "0xc45a0155":return A(V3?FactoryV3:FactoryV2);case "0xddca3f43":return V3?Words(2500):null;
    case "0x0902f1ac":return V3?null:Words(Tokens*Unit,Paid*Unit,0);case "0x3850c7bd":return V3?Words(Math.Sqrt(Paid/Tokens)*Math.Pow(2,96),-100,0,0,0,0,1):null;case "0x1a686502":return V3?Words(Active*Unit):null;
    case "0x18160ddd":return V3?null:Words(Supply*Unit);
    case "0x70a08231":return V3?null:Words((Lp.TryGetValue("0x"+data.Substring(34),out held)?held:0)*Unit);
   }return null;
  }
  public void Event(string address,long block,string tx,string data,params string[] topics){Chain.Events.Add(new ChainLog{Address=address,Block=block,Tx=tx,Data=data,Topics=topics,Index=index++});}
  public string Tx(long block,int n){return "0x"+(block*1000+n).ToString("x").PadLeft(64,'0');}
  // sender = who signed. usd is what the pool received or paid.
  public void Swap(long block,bool buy,double usd,string sender,bool pancake=true,int n=0){
   double t=usd*Tokens/Paid;string tx=Tx(block,n);From[tx]=sender;string router="0x"+new string('e',40);
   if(V3){string data=buy?Words(-t*Unit,usd*Unit,1,1,5):Words(t*Unit,-usd*Unit,1,1,5);Event(Pair,block,tx,pancake?data+Word(0)+Word(0):data,pancake?SwapCodec.SwapPancakeV3:SwapCodec.SwapV3,A(router),A(router));}
   else Event(Pair,block,tx,buy?Words(0,usd*Unit,t*Unit,0):Words(t*Unit,0,0,usd*Unit),SwapCodec.SwapV2,A(router),A(router));
  }
  // ---- LP of V2
  void LpMove(long block,int n,string from,string to,double units){Event(Pair,block,Tx(block,900+n),Words(units*Unit),SwapCodec.Transfer,A(from),A(to));}
  void Own(string who,double units){double b;Lp.TryGetValue(who,out b);Lp[who]=b+units;}
  public void Launch(long block,string who,double units){Supply=units;Event(Pair,block,Tx(block,900),Words(1000),SwapCodec.Transfer,A(LpReader.Zero),A(LpReader.Zero));Own(LpReader.Zero,1000/Unit);LpMove(block,0,LpReader.Zero,who,units);Own(who,units);Event(Pair,block,Tx(block,900),Words(1,1),SwapCodec.MintV2,A(who));}
  public void Add(long block,string who,double units){Supply+=units;LpMove(block,0,LpReader.Zero,who,units);Own(who,units);Event(Pair,block,Tx(block,900),Words(1,1),SwapCodec.MintV2,A(who));}
  public void Send(long block,string from,string to,double units){LpMove(block,1,from,to,units);Own(from,-units);Own(to,units);}
  public void Remove(long block,string who,double units){double left=1-units/Supply;LpMove(block,2,who,Pair,units);LpMove(block,2,Pair,LpReader.Zero,units);Own(who,-units);Event(Pair,block,Tx(block,902),Words(Tokens*(1-left)*Unit,Paid*(1-left)*Unit),SwapCodec.BurnV2,A(who),A(who));Supply-=units;Tokens*=left;Paid*=left;if(left<1e-12){Supply=1000/Unit;Tokens=Paid=1000/Unit;}}
  // Two locks, in the format of each locker.
  public void Uncx(double units,DateTime made,DateTime until,string owner){More[LpReader.Uncx+"0x1f2a1d2f"+ChainWord.Pad(Pair)]=Words(1);More[LpReader.Uncx+"0xccebfa3f"+ChainWord.Pad(Pair)+ChainWord.Pad(0)]=Words(Unix(made),units*Unit,units*Unit,Unix(until),7)+ChainWord.Pad(owner);}
  public static double Unix(DateTime d){return Math.Floor((d-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds);}
  public void Pink(double units,DateTime until,double bps=0,double cycle=0,double step=0,double taken=0){
   More[LpReader.PinkV2+"0xe3676f88"+ChainWord.Pad(Pair)]=Words(1);More[LpReader.PinkV2+"0x332f26d7"+ChainWord.Pad(Pair)+ChainWord.Pad(0)+ChainWord.Pad(0)]=Words(32,1,32,5)+ChainWord.Pad(Pair)+ChainWord.Pad(Who(9))+Words(units*Unit,1700000000,Unix(until),bps,cycle,step,taken*Unit,352,0).Substring(2);}
  // ---- Positions of V3
  public void Start(long block){Event(Pair,block,Tx(block,899),Words(1,1),SwapCodec.StartV3);}
  public void Position(long block,int id,string owner,double units,double low,double high){
   string tx=Tx(block,900+id);Event(Pair,block,tx,"0x"+ChainWord.Pad(Managers)+Words(units*Unit,1,1).Substring(2),SwapCodec.MintV3,A(Managers),Words(low),Words(high));if(low<=-100&&high>-100)Active+=units;
   More["eth_getTransactionReceipt"+tx]=new Dictionary<string,object>{{"logs",new object[]{new Dictionary<string,object>{{"address",Managers},{"topics",new object[]{SwapCodec.Increase,Words(id)}},{"data","0x"}}}}};
   State(id,owner,units,low,high);More[Managers+"0x6352211e"+Word(id)]=A(owner);}
  public void State(int id,string owner,double units,double low,double high){More[Managers+"0x99fbab88"+Word(id)]=Words(0,0)+ChainWord.Pad(Ca)+ChainWord.Pad(Quote)+Words(2500,low,high,units*Unit,0,0,0,0).Substring(2);}
  public void Leave(long block,int id,string owner,double had,double units,double low,double high){Event(Pair,block,Tx(block,900+id),Words(units*Unit,1,1),SwapCodec.BurnV3,A(Managers),Words(low),Words(high));if(low<=-100&&high>-100){double left=1-units/Active;Active-=units;Tokens*=left;Paid*=left;}State(id,owner,had-units,low,high);}
  public AssetKey Key{get{return new AssetKey(Ca,Pair,"pancakeswap");}}
 }
 public partial class MainForm {
  static partial void RiskTests(Dictionary<string,Action> to,FakeNet net){
   to["p0 rug trocas"]=RugSwaps;to["p0 rug trocas falhas"]=RugSwapFaults;to["p0 rug lp v2"]=RugLpV2;to["p0 rug lp bloqueio"]=RugLocks;to["p0 rug lp v3"]=RugLpV3;to["p0 rug lp falhas"]=RugLpFaults;
   to["p0 rug vendas"]=RugSales;to["p0 rug vigia"]=RugWatch;to["p0 rug confirmacao"]=RugConfirm;to["p0 rug operadores"]=RugOperators;to["p0 rug vendas cobertura"]=RugSalesCover;to["p0 rug classes"]=RugClasses;to["p0 rug estudo"]=()=>RugStudy(net);to["p0 rug reinicio"]=RugRestart;to["p0 rug recursos"]=RugCost;
  }
  // The limits of the free nodes (front C): 20 questions in one request, 128 blocks of state and 9,500 blocks of events. Every item of a request counts.
  sealed class RugLimits:ISpareChain {
   public FakeChain Chain;public int Questions;public string Refusal(string s){return Chain.Refusal(s);}
   public ChainAnswer Read(ChainRequest r){Check(r.Asks!=null&&r.Asks.Length>0&&r.Asks.Length<=20&&r.Study!=null,"pedido dentro do limite de 20 perguntas");Questions+=r.Asks.Length;if(r.Block<Chain.Head-128)return new ChainAnswer{Issue=AskIssue.Unsupported,Why="estado antigo demais"};var x=Chain.Read(r);if(r.Asks.All(k=>k.Method.StartsWith("eth_getTransaction",StringComparison.Ordinal)))x.Block=null;return x;}
   public ChainLogs Logs(LogRequest r){Questions++;if(r.From<Chain.Head-9500)return new ChainLogs{Issue=AskIssue.Unsupported,Why="eventos antigos demais"};return Chain.Logs(r);}
  }
  static int Asked{get{return ((RugLimits)SpareChain.Now).Questions;}}
  static void OnChain(RugPool p,Action act){var old=SpareChain.Now;PoolReader.Reset();SwapReader.Reset();SpareChain.Now=new RugLimits{Chain=p.Chain};try{act();}finally{SpareChain.Now=old;PoolReader.Reset();SwapReader.Reset();Studies.Use(null);}}
  static bool RugNear(double? a,double b){return a.HasValue&&Math.Abs(a.Value-b)<=1e-6*Math.Max(1,Math.Abs(b));}
  static void RugSwaps(){
   Check(RugNear(ChainWord.Signed(RugPool.Words(-5e18)),-5e18)&&RugNear(ChainWord.Signed(RugPool.Words(7e20)),7e20)&&ChainWord.Signed("0x"+new string('f',64))==-1&&ChainWord.Number("0x12")==null&&ChainWord.Number(null)==null,"numero com sinal e palavra malformada");
   foreach(bool v3 in new[]{false,true})foreach(bool bnb in new[]{false,true}){
    var p=new RugPool{V3=v3,Quote=bnb?RugPool.Wbnb:RugPool.Usdt};string a=RugPool.Who(1),b=RugPool.Who(2);p.Swap(10,true,100,a);p.Swap(20,false,40,b,true);p.Swap(20,false,10,b,false,1);
    // A Transfer to the pool, and an event of another pool: neither is a trade of this one.
    p.Event(p.Pair,21,p.Tx(21,0),RugPool.Words(5e18),SwapCodec.Transfer,ChainWord.Topic(b),ChainWord.Topic(p.Pair));p.Event(RugPool.Who(50),22,p.Tx(22,0),RugPool.Words(1,0,0,1),SwapCodec.SwapV2);
    OnChain(p,()=>{
     var r=SwapReader.Read(p.Key,1,100,StudyPriority.Normal);Check(r.Complete&&r.Issue==AskIssue.None&&r.From==1&&r.To==100&&r.Rows.Length==3,"trocas do pool certo, sem Transfer "+v3+bnb);double usd=bnb?600:1;
     Check(r.Rows[0].Buy&&RugNear(r.Rows[0].Paid,100)&&RugNear(r.Rows[0].Usd,100*usd)&&RugNear(r.Rows[0].Tokens,2000)&&r.Rows[0].Wallet==a,"compra com valor e quem enviou");
     Check(!r.Rows[1].Buy&&RugNear(r.Rows[1].Usd,40*usd)&&r.Rows[1].Wallet==b&&r.Rows.All(x=>x.Wallet!="0x"+new string('e',40)),"venda, e o roteador nunca aparece como vendedor");
     int asked=p.Chain.Requests;SwapReader.Read(p.Key,1,100,StudyPriority.Normal);Check(p.Chain.Requests-asked==(bnb?2:1),"o pool e os remetentes ja lidos nao sao pedidos de novo");
    });
   }
   var odd=new RugPool();var shape=new PoolShape{Address=odd.Ca,Pair=odd.Pair,Format=PoolShape.V2,First=true,TokenUnit=1,QuoteUnit=1};Func<string,ChainLog> log=d=>new ChainLog{Address=odd.Pair,Data=d,Topics=new[]{SwapCodec.SwapV2}};
   Check(SwapCodec.Read(shape,log(RugPool.Words(5,5,0,0)),1)==null&&SwapCodec.Read(shape,log(RugPool.Words(5,0,0)),1)==null&&SwapCodec.Read(shape,log(null),1)==null,"evento ambiguo ou malformado nao vira troca");Check(!SwapCodec.Read(shape,log(RugPool.Words(5,0,1,7)),null).Usd.HasValue,"sem referencia, valor em dolar desconhecido");
  }
  static void RugSwapFaults(){
   var p=new RugPool();for(int i=0;i<40;i++)p.Swap(100+i*100,true,10,RugPool.Who(i));p.Chain.Head=5000;p.Chain.LogSpan=1000;
   OnChain(p,()=>{
    var all=SwapReader.Read(p.Key,1,5000,StudyPriority.Normal);Check(all.Complete&&all.Rows.Length==40&&all.Rows.Select(x=>x.Tx).Distinct().Count()==40,"intervalo lido em partes, sem repetir");
    p.Chain.LogSpan=100;var part=SwapReader.Read(p.Key,1,5000,StudyPriority.Normal);Check(!part.Complete&&part.To==600&&part.Why!=null&&part.Rows.All(x=>x.Block<=600),"leitura parcial diz ate onde foi");
    p.Chain.Fail=AskIssue.Limited;p.Chain.FailTimes=1;var stop=SwapReader.Read(p.Key,601,5000,StudyPriority.Normal);Check(!stop.Complete&&stop.Issue==AskIssue.Limited&&stop.Rows.Length==0&&stop.To==600,"recusa do no nao vira zero trocas");
    p.Chain.Fail=AskIssue.None;p.Chain.Lag=1000;var late=SwapReader.Read(p.Key,4500,5000,StudyPriority.Normal);Check(!late.Complete&&late.Issue==AskIssue.NotYet,"no atrasado nao vira zero trocas");
    p.Chain.Off="desligado";Check(SwapReader.Read(p.Key,1,10,StudyPriority.Normal).Issue==AskIssue.Off,"acesso desligado");
   });
   OnChain(p,()=>{p.Chain.Off=null;p.Chain.Lag=0;p.Chain.Fail=AskIssue.Transient;p.Chain.FailTimes=1;Check(SwapReader.Read(p.Key,1,10,StudyPriority.Normal).Issue==AskIssue.Transient&&SwapReader.Read(p.Key,1,10,StudyPriority.Normal).Complete,"falha temporaria nao condena o pool");});
   p.Chain.Fail=AskIssue.None;
   foreach(var bad in new[]{new AssetKey(p.Ca,"0x"+new string('d',64),"uniswap"),new AssetKey(p.Ca,p.Ca+":4meme","fourmeme"),new AssetKey(p.Ca,"","x")})OnChain(p,()=>{int n=p.Chain.Requests;var r=SwapReader.Read(bad,1,10,StudyPriority.Normal);Check(r.Issue==AskIssue.Unsupported&&r.Why.Length>10&&p.Chain.Requests==n,"formato sem leitura diz o motivo e nao gasta consulta");});
   var fake=new RugPool{WrongFactory=true};OnChain(fake,()=>Check(SwapReader.Read(fake.Key,1,10,StudyPriority.Normal).Issue==AskIssue.Unsupported,"pool que a fabrica nao reconhece"));
  }
 }
}
