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
  public double Active;int index;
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
   if(to!=Pair)return null;
   switch(f){
    case "0x0dfe1681":return A(Ca);case "0xd21220a7":return A(Quote);case "0xc45a0155":return A(V3?FactoryV3:FactoryV2);case "0xddca3f43":return V3?Words(2500):null;
    case "0x0902f1ac":return V3?null:Words(Tokens*Unit,Paid*Unit,0);case "0x3850c7bd":return V3?Words(Math.Sqrt(Paid/Tokens)*Math.Pow(2,96),-100,0,0,0,0,1):null;case "0x1a686502":return V3?Words(Active*Unit):null;
    case "0x18160ddd":return V3?null:Words(Supply*Unit);
    case "0x70a08231":double b;return V3?null:Words((Lp.TryGetValue("0x"+data.Substring(34),out b)?b:0)*Unit);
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
  public AssetKey Key{get{return new AssetKey(Ca,Pair,"pancakeswap");}}
 }
 public partial class MainForm {
  static partial void RiskTests(Dictionary<string,Action> to,FakeNet net){
   to["p0 rug trocas"]=RugSwaps;to["p0 rug trocas falhas"]=RugSwapFaults;
  }
  static void OnChain(RugPool p,Action act){var old=SpareChain.Now;PoolReader.Reset();SwapReader.Reset();SpareChain.Now=p.Chain;try{act();}finally{SpareChain.Now=old;PoolReader.Reset();SwapReader.Reset();Studies.Use(null);}}
  static bool Close(double? a,double b){return a.HasValue&&Math.Abs(a.Value-b)<=1e-6*Math.Max(1,Math.Abs(b));}
  static void RugSwaps(){
   Check(Close(ChainWord.Signed(RugPool.Words(-5e18)),-5e18)&&Close(ChainWord.Signed(RugPool.Words(7e20)),7e20)&&ChainWord.Signed("0x"+new string('f',64))==-1&&ChainWord.Number("0x12")==null&&ChainWord.Number(null)==null,"numero com sinal e palavra malformada");
   foreach(bool v3 in new[]{false,true})foreach(bool bnb in new[]{false,true}){
    var p=new RugPool{V3=v3,Quote=bnb?RugPool.Wbnb:RugPool.Usdt};string a=RugPool.Who(1),b=RugPool.Who(2);p.Swap(10,true,100,a);p.Swap(20,false,40,b,true);p.Swap(20,false,10,b,false,1);
    // A Transfer to the pool, and an event of another pool: neither is a trade of this one.
    p.Event(p.Pair,21,p.Tx(21,0),RugPool.Words(5e18),SwapCodec.Transfer,ChainWord.Topic(b),ChainWord.Topic(p.Pair));p.Event(RugPool.Who(50),22,p.Tx(22,0),RugPool.Words(1,0,0,1),SwapCodec.SwapV2);
    OnChain(p,()=>{
     var r=SwapReader.Read(p.Key,1,100,StudyPriority.Normal);Check(r.Complete&&r.Issue==AskIssue.None&&r.From==1&&r.To==100&&r.Rows.Length==3,"trocas do pool certo, sem Transfer "+v3+bnb);double usd=bnb?600:1;
     Check(r.Rows[0].Buy&&Close(r.Rows[0].Paid,100)&&Close(r.Rows[0].Usd,100*usd)&&Close(r.Rows[0].Tokens,2000)&&r.Rows[0].Wallet==a,"compra com valor e quem enviou");
     Check(!r.Rows[1].Buy&&Close(r.Rows[1].Usd,40*usd)&&r.Rows[1].Wallet==b&&r.Rows.All(x=>x.Wallet!="0x"+new string('e',40)),"venda, e o roteador nunca aparece como vendedor");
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
