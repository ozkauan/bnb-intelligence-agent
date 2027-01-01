using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 // The study of the size of the entry, with fictitious markets.
 public partial class MainForm {
  static void SizeTests(Dictionary<string,Action> to,FakeNet net){to.Add("p2 tamanhos custo",Size2Cost);to.Add("p2 tamanhos registro",Size2Record);to.Add("p2 tamanhos resultado",Size2Ends);to.Add("p2 tamanhos janela",()=>Size2Window(net));}
  static DeskWeigh Size2Weigh(DeskWorld w,int n,double side=.3){var s=w.Scan.Seen.FirstOrDefault(x=>x.Key.Equals(DeskWorld.Key(w.Chain,n)))??w.Add(n);return new DeskWeigh{Chain=w.Chain,Cohort="c",Step=DeskWeigh.Judged,At=w.T,Seen=s,Quote=s.Quote,Charge=NetCharge.Of(w.Chain,w.Chain==Chains.Solana?100:2000,side,w.T),ChargeAge=5,Rules=NetRules.For(w.Chain)};}
  static void Size2Cost(){
   Check(SizeBook.Sizes.SequenceEqual(new double[]{5,10,25,50,100,250,500}),"os sete tamanhos pedidos");
   foreach(var chain in StudiesP2.Networks)Desk2((d,facts)=>{var w=new DeskWorld(chain,d);var m=Size2Weigh(w,1);var c=SizeBook.Weigh(m);Check(c.Sides.Length==7&&c.Sides.Select(s=>s.Entry).SequenceEqual(SizeBook.Sizes)&&!c.Taxed&&c.Sides.All(s=>s.Tax==null),"sete contas, sem supor o imposto");
    foreach(var s in c.Sides){var r=m.Rules.Copy();r.Entry=s.Entry;double? want=NetMath.RoundTripPct(s.Entry,m.Quote,0,0,m.Charge,r.SlipPct);Check(s.RoundTrip==want&&s.CostOk==(want.HasValue?(bool?)(want<r.Stop):s.CostOk),"a mesma conta do ciclo: "+s.Entry+" "+s.RoundTrip+" "+want);}
    var ok=c.Sides.Where(s=>s.RoundTrip.HasValue).ToArray();Check(ok.Length>=6&&ok[0].Network/ok[0].Entry>ok[ok.Length-1].Network/ok[ok.Length-1].Entry&&ok[0].Impact/ok[0].Entry<ok[ok.Length-1].Impact/ok[ok.Length-1].Entry,"a taxa fixa pesa nos pequenos, e o impacto nos grandes");double low=ok.Min(s=>s.RoundTrip.Value);if(chain==Chains.Ethereum)Check(ok[0].RoundTrip>low&&ok[ok.Length-1].RoundTrip>low,"na Ethereum o menor custo fica no meio");Check(m.Rules.Entry==NetRules.For(chain).Entry,"a entrada em uso nao muda");});
   // What is missing is unknown for every size.
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Solana,d);var m=Size2Weigh(w,1);m.Quote.DepthUsd=m.Quote.RealUsd=null;var c=SizeBook.Weigh(m);Check(c.Sides.All(s=>s.CostOk==null&&s.RoundTrip==null&&s.CostWhy!=null)&&c.RealUsd==null,"sem a profundidade lida nenhum tamanho tem custo");});
  }
  static void Size2Record(){Desk2((d,facts)=>{
   var w=new DeskWorld(Chains.Ethereum,Path.Combine(d,"x"));string dir=Path.Combine(d,"tamanhos");var b=new SizeBook(dir);var m=Size2Weigh(w,1);b.Hear(m);b.Step(null,w.T);Check(b.View.Cases.Length==0,"antes de ler o que ja existe nao anota nada, para nao repetir");
   var blind=Size2Weigh(w,1);blind.Charge=NetCharge.Of(w.Chain,null,null,w.T);b.Hear(blind);var late=Size2Weigh(w,1);late.ChargeAge=5000;b.Hear(late);b.Step(null,w.T);Check(b.View.Cases.Length==0,"custo nao lido ou antigo espera a leitura");
   b.Hear(m);b.Hear(m);var other=Size2Weigh(w,2);other.Step=DeskWeigh.Queued;b.Hear(other);b.Step(null,w.T);b.Hear(m);b.Step(null,w.T);Check(b.View.Cases.Length==1&&File.ReadAllLines(Path.Combine(dir,SizeBook.FileName)).Length==1,"cada mercado uma vez, na primeira avaliacao");
   b.Hear(Size2Weigh(w,3));b=new SizeBook(dir);b.Step(null,w.T);b.Hear(m);b.Step(null,w.T);Check(b.View.Cases.Length==1&&b.View.Cases[0].Sides.Length==7&&b.View.Cases[0].Sides[2].RoundTrip==SizeBook.Weigh(m).Sides[2].RoundTrip,"reabrir nao repete nem muda");File.AppendAllText(Path.Combine(dir,SizeBook.FileName),"{\"Id\":\"c");b=new SizeBook(dir);b.Step(null,w.T);b.Hear(Size2Weigh(w,4));b.Step(null,w.T);Check(b.View.Unreadable==1&&b.View.Cases.Length==2,"linha cortada e contada");b=new SizeBook(dir);b.Step(null,w.T);Check(b.View.Cases.Length==2,"e a seguinte fica inteira");
   var far=new SizeBook(Path.Combine(d,"cheia"));far.Step(null,w.T);for(int i=0;i<SizeBook.Most+7;i++){var x=Size2Weigh(w,1);x.Seen=new NetSeen{Key=DeskWorld.Key(w.Chain,5000+i),Quote=x.Quote};far.Hear(x);}Check(far.Waiting.Item1==SizeBook.Most&&far.Waiting.Item2==7,"fila cheia conta o que perdeu");
   var rows=AmountText.Rows(b.View);Check(rows.Count==21&&rows.Where(r=>r.Chain==Chains.Ethereum).All(r=>r.Markets==2)&&rows.Where(r=>r.Chain!=Chains.Ethereum).All(r=>r.Markets==0&&r.Cost==null),"as redes nao se misturam");string text=AmountText.All(b.View);Check(text.Contains(AmountText.Warning)&&text.Contains("Ainda sem mercados")&&text.Contains("é um teto"),"texto com os limites");
  });}

  sealed class SizeWorld:IIdeaSource {public string C;public IdeaSettings S;public IdeaDesk D;public IdeaCase[] All=new IdeaCase[0];public int Read;public string Chain{get{return C;}}public IdeaSettings Settings(){return S;}public IdeaDesk Desk(){return D;}public IdeaCase[] Cases(DateTime from){return All;}}
  static void Size2Ends(){
   var desk=BDesk();var s=BRules();var up=ICase(1,Idea0,Ramp(1,1.8,1.2,.9));var down=ICase(2,Idea0.AddHours(3),Ramp(1,.5));var gone=ICase(3,Idea0.AddHours(6),new[]{1.0,1.01});var open=ICase(4,Idea0.AddHours(9),Ramp(1,.5));open.Ended=false;var old=ICase(5,Idea0.AddHours(12),Ramp(1,.5),null,"c0");
   var w=new SizeWorld{C=Chains.Bsc,S=s,D=desk,All=new[]{up,down,gone,open,old}};var b=new SizeBook(Path.Combine(NewFolder(),"tamanhos"));b.Step(new IIdeaSource[]{w},Idea0.AddDays(2));var sum=b.View.Sums.Single();Check(sum.All==3&&sum.Ends.Length==2&&sum.Blind==1,"so as encerradas desta coorte, e o buraco nas cotacoes e dito: "+sum.All+" "+sum.Ends.Length);
   var same=ICase(1,Idea0,Ramp(1,1.8,1.2,.9));for(int i=0;i<7;i++){var v=Ch(IdeaKind.Amount,SizeBook.Sizes[i]);var a=IdeaRun.Of(ICase(1,Idea0,Ramp(1,1.8,1.2,.9)),v,s,desk);Check(INear(sum.Ends[0].Percent[i],a.Percent)&&a.Spent==SizeBook.Sizes[i],"a mesma conta do Shadow em US$ "+SizeBook.Sizes[i]);Check(sum.Ends[0].Cost[i]>0&&INear(sum.Ends[0].Cost[i],100*(1-desk.Money(same,same.Path[1],desk.Tokens(same,same.Path[1],SizeBook.Sizes[i],false).Value,1,true,true,false).Value/SizeBook.Sizes[i])),"custo na hora da compra");}
   var rows=AmountText.Rows(b.View).Where(r=>r.Chain==Chains.Bsc).ToArray();Check(rows[0].InUse&&rows.Count(r=>r.InUse)==1&&rows.All(r=>r.Ends==2&&r.Cost.HasValue)&&INear(rows[1].Money.Value,rows[1].Result.Value/10),"tabela da BNB Chain");string text=AmountText.All(b.View);Check(text.Contains("São poucas demais")&&text.Contains("2 de 3 operações")&&text.Contains("Os mercados que ele recusou não entram"),"texto");
   // A price that only came later changes nothing of what was already answered.
   up.Path=new List<IdeaPoint>();b.Step(new IIdeaSource[]{w},Idea0.AddDays(2));Check(b.View.Sums.Single().Ends.Length==2,"operacao encerrada nao e recalculada");w.D=null;b.Step(new IIdeaSource[]{w},Idea0.AddDays(2));Check(b.View.Sums.Length==0,"sem as regras em uso nao ha comparacao");
  }
  static void Size2Window(FakeNet net){P2Clean();string dir=NewFolder();try{using(var f=Open(dir)){
   Check(f.ChainReports().All(r=>!r.Title.StartsWith("Viabilidade")),"sem dados nao ha relatorio");f.sizes.Step(null,DateTime.UtcNow);var x=new DeskWorld(Chains.Ethereum,Path.Combine(NewFolder(),"x"));var y=new DeskWorld(Chains.Solana,Path.Combine(NewFolder(),"y"));for(int i=1;i<=3;i++){DeskFeed.Publish(Size2Weigh(x,i));DeskFeed.Publish(Size2Weigh(y,i,.004));}string cash=P0Book(f);f.sizeNext=double.NegativeInfinity;f.SizeTick();f.sizeTask.Wait(10000);f.sizeNext=double.NegativeInfinity;f.SizeTick();f.sizeTask.Wait(10000);
   Check(f.sizes.View.Cases.Length==6&&f.sizeFault==null,"os avisos do ciclo chegam: "+f.sizes.View.Cases.Length+" "+f.sizeFault);f.Go("Redes");Check(f.netPages.Any(p=>p.Title==SizeTitle),"aba");f.SizeRender();Check(f.sizeGrid.Rows.Count==21&&f.sizeText.Text.Contains("não muda o valor das entradas"),"tela");Check(f.ChainReports().Count(r=>r.Title.StartsWith("Viabilidade por tamanho"))==1,"relatorio");
   string stage=NewFolder();f.ExportChainStudies(stage);string to=Path.Combine(stage,"estudos-cadeia","tamanhos");Check(File.Exists(Path.Combine(to,"tamanhos.txt"))&&File.Exists(Path.Combine(to,SizeBook.FileName)),"exportacao");Check(P0Book(f)==cash&&f.desks.Where(w=>!w.Old).All(w=>w.Trader.Rules.Entry==NetRules.For(w.Trader.Chain).Entry),"nenhuma entrada mudou");
  }}finally{P2Clean();}}
  // Fictitious markets and operations for the pictures.
  internal void DemoSizes(){
   var x=new DeskWorld(Chains.Ethereum,Path.Combine(NewFolder(),"x"));var y=new DeskWorld(Chains.Solana,Path.Combine(NewFolder(),"y"));sizes=new SizeBook(Path.Combine(NewFolder(),"t"));sizes.Step(null,DateTime.UtcNow);for(int i=1;i<=40;i++){x.Liquidity=12000+i*2500;sizes.Hear(Size2Weigh(x,i,.1+i*.02));}for(int i=1;i<=7;i++){y.Liquidity=12000+i*6000;sizes.Hear(Size2Weigh(y,i,.004));}
   var all=IPast(36,false,9);sizes.Step(new IIdeaSource[]{new SizeWorld{C=Chains.Bsc,S=BRules(),D=BDesk(),All=all}},DateTime.UtcNow);
  }
 }
}
