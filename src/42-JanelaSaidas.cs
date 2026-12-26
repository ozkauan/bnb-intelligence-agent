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
 public partial class MainForm{
  Dictionary<string,Token> exitProof=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase);
  Dictionary<string,DateTime> exitRetries=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  bool exitWorker;
  async Task RenewExits(){
   if(exitWorker||storageFault||!exitSwitch.Checked||closing)return;
   exitWorker=true;
   try{
    var now=DateTime.UtcNow;var current=books.Values.SelectMany(b=>b.Positions).Where(p=>PublicApi.IsAddress(p.Address)).GroupBy(p=>ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex)).Select(g=>g.First()).ToArray();
    foreach(var key in exitProof.Keys.Where(k=>now-exitProof[k].SecuritySeen>TimeSpan.FromMinutes(6)).ToArray())exitProof.Remove(key);
    PruneAttempts(exitRetries,now);
    foreach(var p in current){
     string id=ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex);
     Token t=PositionQuote(p);
     bool missing=!Timely(t,15);
     if(!missing&&t.EffectiveSellTax.HasValue&&DateTime.UtcNow-t.SecuritySeen<TimeSpan.FromMinutes(4))continue;
     if(!CanAttempt(exitRetries,id,now,missing?20:45))continue;
     exitRetries[id]=now;
     var clone=t==null?null:t.Copy();if(clone!=null)clone.FallbackSellTax=null;
     if(missing)clone=await Task.Run(()=>PublicApi.ExactPool(p.Address,p.EntryPair,p.EntryDex));
     if(closing||!exitSwitch.Checked)return;
     if(clone==null){DiagnosticsLog.Write("exit_guard","ca,par,estado",p.Address,p.EntryPair,"Par sem preço confirmado");continue;}
     if(missing)TrackQuotes(new[]{clone},"Recuperação de posição");
     var renewed=await Task.Run(()=>PublicApi.AuditSecurity(clone));
     if(closing||!exitSwitch.Checked)return;
     if(renewed.RecentSecurity&&ObservationResearch.SamePair(p.EntryPair,p.EntryDex,renewed))exitProof[id]=renewed;
     DiagnosticsLog.Write("exit_guard","ca,par,estado",p.Address,p.EntryPair,renewed.RecentSecurity&&renewed.EffectiveSellTax.HasValue?"Taxa renovada":"Sem taxa confirmada");
     break;
    }
   }catch(Exception e){Log("Monitor independente • "+e.Message);}finally{exitWorker=false;}
  }
  static Token AttachExitProof(Token q,Token proof){
   if(q==null||proof==null||!proof.RecentSecurity||q.SecuritySeen>=proof.SecuritySeen||!MultiEvidence.AddressEquals(q.Address,proof.Address)||!ObservationResearch.SamePair(q.Pair,q.Dex,proof))return q;
   var t=q.Copy();t.SecuritySeen=proof.SecuritySeen;t.Honey=proof.Honey;t.CannotSell=proof.CannotSell;t.Mint=proof.Mint;t.Blacklist=proof.Blacklist;t.SellTax=proof.SellTax;t.BuyTax=proof.BuyTax;return t;
  }
  Token PositionQuote(Position p){
   Token proof;exitProof.TryGetValue(ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex),out proof);
   var t=AttachExitProof(BasePositionQuote(p),proof);
   // Last confirmed sell tax, for open positions only. An unavailable auditor must not switch off stop loss.
   if(t!=null&&!t.EffectiveSellTax.HasValue&&p.LastSellTax.HasValue){t=t.Copy();t.FallbackSellTax=p.LastSellTax;}
   return t;
  }
  static bool Balanced(Book b,double initial){
   if(b==null||b.History==null||b.Positions==null||double.IsInfinity(b.Cash)||double.IsNaN(b.Cash)||b.Cash<0)return false;
   double cash=initial;
   foreach(var t in b.History){if(t==null||!(t.Amount>=0)||double.IsInfinity(t.Amount))return false;
    if(t.Side=="Compra virtual")cash-=t.Amount;else if(t.Side=="Venda virtual")cash+=t.Amount;else return false;}
   return Math.Abs(cash-b.Cash)<.005&&b.Positions.All(p=>p!=null&&p.Cost>0&&p.Qty>0&&!double.IsInfinity(p.Qty))&&b.Positions.Select(p=>p.Address).Distinct(StringComparer.OrdinalIgnoreCase).Count()==b.Positions.Count;
  }
  void Emergency(){
   autoPaper.Checked=false;autoScan.Checked=false;exitSwitch.Checked=false;CancelQueues("Parada F12");SaveAll();UpdateAgent();Log("F12 • simulação parada, posições mantidas sem monitoramento");
  }
  protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
   if(keyData==Keys.F12&&exitSwitch!=null){Emergency();return true;}return base.ProcessCmdKey(ref msg,keyData);
  }
  // In memory only: storageFault keeps this window from writing to the data folder.
  public static void RegressionTest(){
   Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("Regressao: "+name);};
   string ca="0x"+new string('1',40),pool="0x"+new string('2',40);var ser=new JavaScriptSerializer();
   Func<int,Token> quote=age=>new Token{Address=ca,Pair=pool,Dex="dex",Source="test",Price=1,Liquidity=20000,Volume=5000,Buys=50,Sells=10,Change=5,Age=500,MC=100000,Seen=DateTime.UtcNow.AddSeconds(-age)};
   using(var f=new MainForm(true)){f.storageFault=true;
    var today=DateTime.Now.Date;foreach(int minute in new[]{1,1439}){
     var saved=new Book{Cash=280};saved.History.Add(new Trade{Side="Venda virtual",Time=today.AddMinutes(minute),Pnl=-20,OutcomePnl=-20});
     f.book=ser.Deserialize<Book>(ser.Serialize(saved));check(f.DailyHalt(),"limite diario apos reiniciar");LocalTimes(f.book);check(f.book.History[0].Time.Date==today,"data local do historico");
    }
    f.book=f.books[PortfolioRules.Shared];
    var old=quote(20);old.NarrativeScore=80;old.VolumeGrowth=50;f.tokens[ca]=old;f.Merge(quote(0));
    check(f.tokens[ca].NarrativeScore==80&&f.tokens[ca].VolumeGrowth==50&&f.Strategy(f.tokens[ca])=="Narrativa","setup narrativa no monitor de 5s");
    var before=quote(40);var after=quote(0);after.Volume=6000;after.CarryVolume(before);check(Math.Abs(after.VolumeGrowth.Value-20)<.001,"crescimento em 40s");
    var stale=quote(600);var late=quote(0);late.CarryVolume(stale);check(!late.VolumeGrowth.HasValue,"base antiga de volume");
    var crash=quote(0);crash.Price=.2;crash.SellTax=1;crash.SecuritySeen=DateTime.UtcNow.AddMinutes(-6);f.tokens[ca]=crash;
    var p=new Position{Address=ca,EntryPair=pool,EntryDex="dex",Cost=5,InitialCost=5,Qty=5};
    check(!f.MarkValue(p).HasValue,"imposto nunca visto continua ND");p.LastSellTax=3;check(f.MarkValue(p)<1.1&&f.MarkValue(p)>0,"stop avaliavel sem GoPlus");
    check(!crash.FallbackSellTax.HasValue&&!crash.EffectiveSellTax.HasValue,"imposto antigo nao vaza para entradas");
    var safe=quote(0);safe.SecuritySeen=DateTime.UtcNow;safe.Honey=safe.Mint=safe.Blacklist=safe.CannotSell=0;safe.BuyTax=safe.SellTax=1;safe.Top=20;safe.Dev=1;
    check(PaperProfile.SecurityGate(safe,45,10)==null,"contrato limpo");
    safe.OwnerRisks=PublicApi.OwnerPowers(ser.DeserializeObject("{\"hidden_owner\":\"1\",\"selfdestruct\":\"0\"}"));
    check(safe.OwnerRisks=="hidden_owner"&&PaperProfile.SecurityGate(safe,45,10)!=null,"dono oculto bloqueia entrada");
   }
  }
  public static void ReplayCaptureTest(){
   Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("Captura do replay: "+name);};
   string ca="0x"+new string('1',40),pool="0x"+new string('2',40),moved="0x"+new string('3',40);
   Func<Token> quote=()=>new Token{Address=ca,Pair=pool,Dex="dex",Source="test",Price=2,Liquidity=20000,Volume=20000,Buys=50,Sells=10,Change=5,Age=500,MC=100000,NarrativeScore=80,VolumeGrowth=50,Seen=DateTime.UtcNow,SecuritySeen=DateTime.UtcNow,SellTax=1,BuyTax=1};
   using(var f=new MainForm(true)){f.storageFault=true;
    var t=quote();f.tokens[ca]=t;var row=f.Capture(new[]{t},true).Rows.Single();
    check(row.Volume==20000&&row.Buys==50&&row.Sells==10&&row.Seen==t.Seen&&row.Setup=="Narrativa"&&row.Profile=="Conservador"&&row.MaxMinutes==f.DurationFor("Narrativa")&&row.Eligible.Count==0,"dados da fila");
    var held=new Position{Address=ca,EntryPair=pool,EntryDex="dex",Cost=5,InitialCost=5,Qty=2,LastSellTax=1};f.books[PortfolioRules.Shared].Positions.Add(held);
    check(f.Capture(new[]{t},true).Rows.Count==1,"posicao no mesmo par nao duplica");
    var other=quote();other.Pair=moved;f.tokens[ca]=other;f.trackedQuotes[ObservationResearch.Key(t)]=t;var rows=f.Capture(new[]{other},false).Rows;
    check(rows.Count==2&&rows[1].Pair==pool&&rows[1].Price==2&&rows[1].Eligible.Count==0,"par original da posicao gravado");
    f.exitProof[ObservationResearch.Key(t)]=new Token{Address=ca,Pair=pool,Dex="dex",SecuritySeen=DateTime.UtcNow.AddSeconds(1),Honey=1,SellTax=1};f.tokens[ca]=t;
    check(f.Capture(new[]{t},true).Rows.Single().Blocked,"bloqueio visto so na renovacao da posicao");
    f.RunReplay();check(f.replayGrid.Rows.Count==0,"amostra minima");
    var start=DateTime.UtcNow.AddHours(-1);for(int i=0;i<30;i++)f.frames.Add(ReplayTests.Frame(start.AddSeconds(30*i),i%3!=0,1+i*.001,100000,i));
    foreach(var x in f.frames)x.Key=f.ReplayKey();f.RunReplay();check(f.replayGrid.Rows.Count==0,"leituras do monitor nao contam como ciclos");
    for(int i=30;i<70;i++)f.frames.Add(ReplayTests.Frame(start.AddSeconds(30*i),false,1+i*.001,100000,i));foreach(var x in f.frames)x.Key=f.ReplayKey();
    f.RunReplay();check(f.replayGrid.Rows.Count==3*f.ActiveBookNames().Count()&&f.replayGrid.Columns.Count==13,"tabela do replay");
    foreach(var x in f.frames)x.Schema=0;f.RunReplay();check(f.replayGrid.Rows.Count==0&&f.replayState.Text.Contains("70 capturas antigas ignoradas"),"capturas antigas separadas");
   }
  }
  public static void RecoveryTest(){
   var b=new Book{Cash=295};var address="0x"+new string('1',40);var pool="0x"+new string('2',40);
   b.Positions.Add(new Position{Address=address,Cost=5,Qty=4,EntryPair=pool,EntryDex="dex",MaxMinutes=38});b.History.Add(new Trade{Side="Compra virtual",Amount=5});
   var serializer=new JavaScriptSerializer();var restored=serializer.Deserialize<Book>(serializer.Serialize(b));
   if(!Balanced(restored,300)||restored.Positions[0].MaxMinutes!=38)throw new Exception("Recuperação de posição");
   restored.Cash-=5;if(Balanced(restored,300))throw new Exception("Divergência de caixa");
   var t=new Token{Address=address,Pair=pool,Dex="dex",Price=1,Seen=DateTime.UtcNow,SecuritySeen=DateTime.UtcNow.AddMinutes(-7),SellTax=2};
   var proof=t.Copy();proof.Price=5;proof.SecuritySeen=DateTime.UtcNow;proof.SellTax=3;
   var q=AttachExitProof(t,proof);
   if(q.Price!=1||q.EffectiveSellTax!=3||t.EffectiveSellTax.HasValue)throw new Exception("Renovação independente");
   proof.Pair=address;if(AttachExitProof(t,proof).EffectiveSellTax.HasValue)throw new Exception("Rejeitar outro par");
  }
 }
}
