using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 public static class ReplayTests{
  static readonly string CA="0x"+new string('1',40),Pool="0x"+new string('2',40);const string Book="Moderado";
  // step changes the trade count, so each new capture carries new activity.
  public static MarketFrame Frame(DateTime time,bool tick,double price,double liquidity,int step){
   var f=new MarketFrame{Time=time,Tick=tick,Schema=ReplayEngine.Schema};
   f.Rows.Add(new MarketSample{Address=CA,Pair=Pool,Dex="dex",Seen=time,Price=price,Liquidity=liquidity,Volume=1000,Buys=10+step,Sells=5,BuyTax=0,SellTax=0,Opportunity=80,Setup="Momentum",Profile=Book,MaxMinutes=120,Eligible=new List<string>{Book,PortfolioRules.Shared}});return f;
  }
  // Watch at 0s, queue at 10s, fill at 20s, then one capture every 10s for each extra price.
  static List<MarketFrame> Path(DateTime t0,params double[] prices){
   var list=new List<MarketFrame>();for(int i=0;i<3+prices.Length;i++)list.Add(Frame(t0.AddSeconds(10*i),i>0,i<3?1:prices[i-3],100000,i));return list;
  }
  static ReplayResult Play(IEnumerable<MarketFrame> frames,ReplaySettings settings=null){return ReplayEngine.Run(frames,Book,"teste",settings??new ReplaySettings());}
  public static void Run(){
   Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("Replay: "+name);};
   var t0=DateTime.Now.Date.AddHours(12).ToUniversalTime();var s=new ReplaySettings();ReplayResult r;List<MarketFrame> x;
   // Watch and queue.
   x=Path(t0);r=Play(x.Take(1));check(r.Watched==1&&r.Queued==0&&r.Filled==0,"observa antes de comprar");
   r=Play(x.Take(2));check(r.Queued==1&&r.Filled==0,"fila independente nao compra na mesma cotacao");
   r=Play(x);check(r.Filled==1&&r.Open==1&&r.Closed==0&&r.Lost==0,"compra na cotacao seguinte");
   check(Play(x.Select(f=>{f.Tick=true;return f;})).Watched==0,"leitura do monitor nao inicia observacao");
   x=Path(t0,1,1,1,1,1,1,1,1,1);foreach(var f in x)f.Rows[0].Buys=10;r=Play(x);check(r.Queued==0&&r.Lost==1&&r.Blind==0&&r.Losses.ContainsKey("Observacao: expirou em 90s"),"sem atividade nova a observacao expira");
   x=Path(t0);x[1].Time=x[1].Rows[0].Seen=t0.AddMinutes(5);r=Play(x.Take(2));check(r.Lost==1&&r.Blind==1,"janela sem captura fica desconhecida");
   x=Path(t0);x[2].Time=x[2].Rows[0].Seen=t0.AddSeconds(60);r=Play(x);check(r.Filled==0&&r.Blind==1,"fila expira em 45s");
   x=Path(t0);x[2].Rows[0].Price=1.03;r=Play(x);check(r.Filled==0&&r.Losses.ContainsKey("Fila: Desvio acima da tolerancia"),"preco fugiu na fila");
   check(Play(x,s.Stress()).Filled==0,"stress nao afrouxa a tolerancia");
   x=Path(t0);x[2].Rows[0].Eligible.Clear();check(Play(x).Filled==0,"filtro deixou de passar na fila");
   x=Path(t0);x[1].Rows[0].Setup="New Pool";r=Play(x);check(r.Queued==0&&r.Losses.ContainsKey("Observacao: Setup mudou"),"setup mudou na observacao");
   x=Path(t0);x[2].Rows[0].Seen=t0.AddSeconds(5);r=Play(x);check(r.Filled==0&&r.Lost==0,"cotacao anterior a ordem espera a proxima");
   // Dynamic exits against hand-computed cash flows.
   double qty=PaperMath.Buy(5,s.Gas,s.Fee,s.Slip,0,100000);Func<double,double,double> sell=(price,part)=>PaperMath.Sell(qty*part*price,s.Gas,s.Fee,s.Slip,0,100000,false);
   r=Play(Path(t0,1.6,2,1.5));check(r.Partials==1&&r.Closed==1&&r.Exits.ContainsKey("Trailing stop")&&Math.Abs(r.Pnl-(sell(1.6,.5)+sell(1.5,.5)-5))<1e-9,"venda parcial e trailing");
   check(Math.Abs(r.Equity-r.Initial-r.Pnl)<1e-9,"caixa confere com o resultado");
   r=Play(Path(t0,1.6,2,1.95));check(r.Partials==1&&r.Closed==0&&r.Open==1&&r.Equity>r.Initial,"resto da posicao segue aberto");
   r=Play(Path(t0,1.6,2,1.5),new ReplaySettings{Dynamic=false});check(r.Partials==0&&r.Exits.ContainsKey("Take profit")&&Math.Abs(r.Pnl-(sell(1.6,1)-5))<1e-9,"modo fixo");
   x=Path(t0,1);x[3].Rows[0].Liquidity=40000;check(Play(x).Exits.ContainsKey("Liquidez caiu mais de 50%"),"queda de liquidez");
   x=Path(t0,.5);x[3].Rows[0].SellTax=null;check(Play(x).Exits.ContainsKey("Stop loss"),"stop usa o ultimo imposto conhecido");
   x=Path(t0,1);x[3].Rows[0].Blocked=x[3].Rows[0].Alert=true;r=Play(x);check(r.Closed==1&&Math.Abs(r.Pnl+5)<1e-9,"token travado perde tudo");
   x=Path(t0,.5);x[3].Time=t0.AddSeconds(60);x[3].Rows[0].Seen=t0.AddSeconds(40);r=Play(x);check(r.Closed==0&&!r.Complete,"preco velho nao dispara saida nem avalia patrimonio");
   x=Path(t0,1);x[3].Time=x[3].Rows[0].Seen=t0.AddMinutes(121);r=Play(x);check(r.Exits.ContainsKey("Prazo 120min")&&r.Missing==1,"prazo e lacuna");
   // Risk limits and look-ahead.
   check(Play(Path(t0),new ReplaySettings{Exposure=4}).Watched==0,"limite de exposicao");
   x=Path(t0,.5);var again=Frame(t0.AddSeconds(40),false,1,100000,9);again.Rows[0].Address="0x"+new string('4',40);x.Add(again);
   check(Play(x).Watched==2&&Play(x,new ReplaySettings{DailyLoss=1}).Watched==1&&Play(x,new ReplaySettings{LossStreak=1}).Watched==1&&Play(x,new ReplaySettings{MaxDrawdown=1}).Watched==1,"perda diaria, sequencia e drawdown");
   x=Path(t0,1.6,2,1.5);check(Play(x.Take(5)).Partials==1&&Play(x.Take(4)).Partials==1&&Play(x.Take(3)).Partials==0,"decisao nao usa capturas futuras");
   // Storage of the captures.
   var ser=new JavaScriptSerializer();var copy=x.Select(f=>ser.Deserialize<MarketFrame>(ser.Serialize(f))).ToArray();
   check(Math.Abs(Play(copy).Pnl-Play(x).Pnl)<1e-9&&copy[1].Tick&&ser.Deserialize<MarketFrame>("{\"Rows\":[]}").Schema==0,"captura salva e relida");
   var many=new List<MarketFrame>();for(int i=0;i<3005;i++){many.Add(new MarketFrame());many.Add(new MarketFrame{Tick=true});}
   MainForm.TrimFrames(many);check(many.Count(f=>!f.Tick)==3000&&many.Count==6001,"limite de ciclos");
   check(MainForm.SplitAt(new[]{new MarketFrame(),new MarketFrame{Tick=true},new MarketFrame{Tick=true},new MarketFrame()},.5)==3,"divisao por ciclos");
  }
 }
}
