using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 public partial class MainForm {
  static LiquidityAudit RugAudit(RugPool p,LpLedger l=null,params string[] creators){return LpReader.Read(p.Key,l??new LpLedger(),creators,1,StudyPriority.Normal);}
  static StudyReading RugRow(IEnumerable<StudyReading> all,string key){return all.Single(i=>i.Key==key);}
  // Every reading that a study makes has to pass the shared contract.
  static List<StudyReading> RugSound(List<StudyReading> all){foreach(var i in all)Check(StudyReading.Flaw(i)==null,i.Key+": "+StudyReading.Flaw(i));return all;}
  static void RugLpV2(){
   string dev=RugPool.Who(1),other=RugPool.Who(2),box=RugPool.Who(3);
   var p=new RugPool();p.Launch(500,dev,1000);OnChain(p,()=>{
    var l=new LpLedger();var x=RugAudit(p,l,dev);Check(x.Ok&&x.Whole&&x.Coverage>.999&&RugNear(x.Pct(x.Wallets),100)&&x.Burned/x.Supply<1e-9&&RugNear(x.Creator,100)&&x.OwnerKind=="carteira"&&x.Owner==dev,"LP inteira na carteira do criador");
    var r=RugSound(LpReader.Readings(x));Check(RugRow(r,"lp_livre_pct").State==ReadingState.Proven&&RugRow(r,"lp_livre_pct").Block==1000&&RugRow(r,"lp_livre_pct").Trust==Trust.High&&!RugRow(r,"lp_bloqueador").Has&&RugRow(r,"lp_removida_pct").Value==0,"leituras comprovadas com bloco");
    p.Send(1100,dev,LpReader.Dead,600);p.Send(1101,dev,box,150);p.Send(1102,dev,other,2);p.Contracts.Add(box);p.Chain.Head=1200;int asked=Asked;x=RugAudit(p,l,dev);
    Check(x.Ok&&RugNear(x.Pct(x.Burned),60)&&RugNear(x.Pct(x.Contracts),15.2)&&RugNear(x.Pct(x.Wallets),24.8)&&x.Unknown==0&&l.From<500,"queimada, em contrato e livre somam cem");Check(Asked-asked<=12,"perguntas da segunda auditoria: "+(Asked-asked));
    // Partial removal, new liquidity, and then the total removal.
    p.Remove(1300,dev,100);p.Add(1310,other,200);p.Chain.Head=1400;x=RugAudit(p,l,dev);Check(RugNear(x.Removed,10)&&x.Removes==1&&x.Adds==2,"retirada parcial continua visivel depois de uma adicao: "+x.Removed);
    var rest=p.Lp.Where(k=>k.Key!=LpReader.Zero&&k.Value>0).ToArray();foreach(var k in rest)p.Remove(1500,k.Key,k.Value);p.Chain.Head=1600;x=RugAudit(p,l,dev);r=RugSound(LpReader.Readings(x));
    Check(x.Ok&&x.Supply==0&&x.Removed>99.99&&RugRow(r,"lp_removida_pct").Value>99.99&&!RugRow(r,"lp_queimada_pct").Has&&!RugRow(r,"lp_livre_pct").Has,"pool vazio nao aparece como LP cem por cento queimada");
   });
   // The owner cannot be found: the share stays without an owner, and does not become free or safe.
   var hidden=new RugPool();hidden.Launch(500,dev,1000);hidden.Lp[RugPool.Who(8)]=700;hidden.Lp[dev]=300;OnChain(hidden,()=>{var x=RugAudit(hidden);var r=RugSound(LpReader.Readings(x));Check(RugNear(RugRow(r,"lp_sem_dono_pct").Value,70)&&RugRow(r,"lp_livre_pct").Limits.Contains("mínimo")&&RugRow(r,"lp_livre_pct").Trust==Trust.Low&&!RugRow(r,"lp_criador_pct").Has,"dono nao encontrado continua desconhecido");});
   Check(RugNear(LpReader.RemovedPct(new[]{new LpMove{Units=100},new LpMove{Units=50,Out=true},new LpMove{Units=25,Out=true}},25),75)&&LpReader.RemovedPct(new LpMove[0],5)==0,"conta da retirada");
   Check(LpReader.IsWallet("0x")&&LpReader.IsWallet("0xef0100"+new string('1',40))&&!LpReader.IsWallet("0x6001")&&!LpReader.IsWallet("0xef0100"),"carteira com delegacao continua carteira");
  }
  static void RugLocks(){
   string dev=RugPool.Who(1);var now=new FakeChain().At(1000);
   Func<Action<RugPool>,LiquidityAudit> run=set=>{var p=new RugPool();p.Launch(500,dev,1000);set(p);LiquidityAudit x=null;OnChain(p,()=>{LpReader.Register();x=RugAudit(p,null,dev);RugSound(LpReader.Readings(x));});return x;};
   var part=run(p=>{p.Send(600,dev,LpReader.Uncx,400);p.Uncx(400,now.AddDays(-1),now.AddDays(30),dev);});var r=LpReader.Readings(part);
   Check(RugNear(part.Pct(part.Locked),40)&&RugNear(part.Pct(part.Wallets),60)&&RugRow(r,"lp_bloqueador").Text.Contains("UNCX")&&RugRow(r,"lp_desbloqueio_utc").Text==now.AddDays(30).ToString("yyyy-MM-ddTHH:mm:ssZ"),"LP parcialmente bloqueada, com vencimento");
   var over=run(p=>{p.Send(600,dev,LpReader.Uncx,400);p.Uncx(400,now.AddDays(-9),now.AddDays(-1),dev);});Check(over.Locked==0&&RugNear(over.Pct(over.Wallets),100)&&over.NextUnlock==null,"bloqueio vencido volta a ser livre");
   var pink=run(p=>{p.Send(600,dev,LpReader.PinkV2,900);p.Pink(900,now.AddDays(5));});Check(RugNear(pink.Pct(pink.Locked),90)&&pink.NextUnlock.HasValue&&pink.Locks[0].Locker=="PinkLock v2","PinkLock v2");
   var steps=run(p=>{p.Send(600,dev,LpReader.PinkV2,900);p.Pink(900,now.AddDays(-10),2000,86400,1000);});Check(steps.Locked==0&&RugNear(steps.Pct(steps.Wallets),100),"parcelas ja liberadas nao sao bloqueio");
   steps=run(p=>{p.Send(600,dev,LpReader.PinkV2,900);p.Pink(900,now.AddDays(-3).AddHours(-1),2000,86400,1000);});Check(RugNear(steps.Pct(steps.Locked),45)&&RugNear(steps.Pct(steps.Wallets),55),"liberacao por parcelas: "+steps.Pct(steps.Locked));
   // Another format, a date in milliseconds, records bigger than the balance: the balance stays, the date does not.
   foreach(var bad in new Action<RugPool>[]{p=>{},p=>p.Uncx(400,now.AddDays(-1),new DateTime(1971,1,1,0,0,0,DateTimeKind.Utc),dev),p=>p.Uncx(4000,now.AddDays(-1),now.AddDays(30),dev)}){var x=run(p=>{p.Send(600,dev,LpReader.Uncx,400);bad(p);});r=LpReader.Readings(x);Check(x.Locked==0&&RugNear(x.Pct(x.LockedUnproven),40)&&!RugRow(r,"lp_desbloqueio_utc").Has&&RugRow(r,"lp_bloqueada_pct").Value==0&&RugRow(r,"lp_bloqueada_pct").Limits.Contains("vencimento não verificado"),"bloqueador conhecido sem data provada");}
   var v1=run(p=>p.Send(600,dev,LpReader.PinkV1,500));Check(RugNear(v1.Pct(v1.LockedUnproven),50)&&v1.Locked==0,"PinkLock v1: saldo provado, vencimento desconhecido");
   Check(LpReader.ReadPink("0x"+new string('f',64*12),"x").Count==0&&LpReader.ReadUncx("0x")==null&&LpReader.ReadUncx(null)==null,"registro malformado nao vira bloqueio");
  }
  static void RugLpV3(){
   string dev=RugPool.Who(1),fan=RugPool.Who(2),box=RugPool.Who(3);var p=new RugPool{V3=true};p.Contracts.Add(box);
   p.Start(499);p.Position(500,1,dev,700,-1000,1000);p.Position(600,2,LpReader.Dead,200,-1000,1000);p.Position(700,3,box,100,-1000,1000);p.Position(710,4,fan,5000,2000,3000);
   OnChain(p,()=>{
    var l=new LpLedger();var x=RugAudit(p,l,dev);var r=RugSound(LpReader.Readings(x));Check(x.Ok&&x.Whole&&x.Format==PoolShape.V3&&x.Positions==3&&RugNear(x.Pct(x.Wallets),70)&&RugNear(x.Pct(x.Burned),20)&&RugNear(x.Pct(x.Contracts),10)&&x.Coverage==1,"posicoes na faixa atual, sem contar a que esta fora do preco");
    Check(RugRow(r,"lp_livre_pct").Limits.Contains("faixa")&&RugRow(r,"lp_removida_pct").State==ReadingState.Estimated&&RugNear(RugRow(r,"lp_maior_dono_pct").Value,70)&&RugNear(x.Creator,70),"a limitacao da liquidez concentrada aparece");
    p.Leave(1100,1,dev,700,700,-1000,1000);p.Chain.Head=1200;x=RugAudit(p,l,dev);Check(x.Ok&&x.Removes==1&&RugNear(x.Pct(x.Wallets),0)&&x.Removed>50,"retirada de uma posicao V3: "+x.Removed);
    p.Event(p.Pair,1210,p.Tx(1210,0),RugPool.Words(0,1,1),SwapCodec.BurnV3,ChainWord.Topic(dev));p.Chain.Head=1220;Check(RugAudit(p,l,dev).Removes==1,"coletar taxas nao e retirada");
   });
   var blind=new RugPool{V3=true};blind.Position(500,1,dev,700,-1000,1000);blind.More.Clear();OnChain(blind,()=>{var x=RugAudit(blind,null,dev);var r=RugSound(LpReader.Readings(x));Check(x.Ok&&x.Coverage==0&&RugNear(RugRow(r,"lp_sem_dono_pct").Value,100)&&!RugRow(r,"lp_maior_dono_pct").Has&&RugRow(r,"lp_livre_pct").Trust==Trust.Low,"posicao sem recibo: dono desconhecido");});
  }
  static void RugLpFaults(){
   string dev=RugPool.Who(1);var p=new RugPool();p.Launch(500,dev,1000);
   foreach(var issue in new[]{AskIssue.Limited,AskIssue.Busy,AskIssue.Transient,AskIssue.NotYet})for(int ok=0;ok<6;ok++){
    int left=ok;var seen=new RugPool();seen.Launch(500,dev,1000);OnChain(seen,()=>{
     // The failure enters after some questions were answered, so that every step meets it.
     var chain=new RugOutage{Inner=seen.Chain,After=left,Issue=issue};SpareChain.Now=chain;var x=RugAudit(seen,null,dev);var r=RugSound(LpReader.Readings(x));if(!x.Ok)Check(r.All(i=>!i.Has||i.Key=="lp_formato")&&r.Count==LpReader.Keys.Length+1&&x.Issue==issue&&x.Reason!=null,"falha nao vira numero: "+issue+" "+left);
     chain.After=int.MaxValue;Check(RugAudit(seen,null,dev).Ok,"volta quando a rede volta");
    });}
   OnChain(p,()=>{p.Chain.Off="desligado";var r=LpReader.Readings(RugAudit(p));Check(r.All(i=>i.State==ReadingState.NotAsked),"acesso desligado: nao consultado");});p.Chain.Off=null;
   var v4=new AssetKey(p.Ca,"0x"+new string('d',64),"uniswap");OnChain(p,()=>{var r=RugSound(LpReader.Readings(LpReader.Read(v4,new LpLedger(),null,1,StudyPriority.Normal)));Check(RugRow(r,"lp_formato").Text=="sem leitura"&&r.Where(i=>i.Key!="lp_formato").All(i=>i.State==ReadingState.Unknown&&i.Why.Contains("V4")),"formato sem leitura diz o motivo");});
   var cut=new RugPool();cut.Launch(500,dev,1000);cut.Chain.LogSpan=50;OnChain(cut,()=>{var l=new LpLedger();var x=RugAudit(cut,l);Check(x.Ok&&!x.Whole&&l.To<cut.Chain.Head,"historico em partes, e diz que falta");for(int i=0;i<4;i++)x=RugAudit(cut,l);Check(x.Whole&&l.To==cut.Chain.Head,"as proximas auditorias completam");});
  }
  sealed class RugOutage:ISpareChain {
   public ISpareChain Inner;public int After;public AskIssue Issue;
   public string Refusal(string s){return null;}
   public ChainAnswer Read(ChainRequest r){return After-->0?Inner.Read(r):new ChainAnswer{Issue=Issue,Why="falha simulada"};}
   public ChainLogs Logs(LogRequest r){return After-->0?Inner.Logs(r):new ChainLogs{Issue=Issue,Why="falha simulada"};}
  }
  static void RugSales(){
   var old=Swaps.Read;Swaps.Read=SwapReader.Read;
   try{
    var p=new RugPool();for(int i=0;i<12;i++)p.Swap(510+i*10,true,20,RugPool.Who(i));p.Event(p.Ca,505,p.Tx(505,0),RugPool.Words(1),SwapCodec.Transfer,ChainWord.Topic(RugPool.Who(1)),ChainWord.Topic(p.Pair));
    OnChain(p,()=>{
     SwapReader.Read(p.Key,500,1000,StudyPriority.Normal,100,false);var l=new SalesLedger();var head=SalesReader.Update(p.Key,l,1,StudyPriority.Normal);var r=RugSound(SalesReader.Readings(l,head));
     Check(RugRow(r,"compras_reais_n").Value==12&&RugRow(r,"vendas_reais_n").Value==0&&RugRow(r,"vendas_reais_n").State==ReadingState.Proven&&!RugRow(r,"ultima_venda_min").Has&&!RugRow(r,"maior_vendedor_pct").Has&&!RugRow(r,"vendas_concentradas").Has,"token legitimo sem vendas no inicio: zero comprovado, e o resto desconhecido");
     Check(RugRow(r,"transferencias_sem_troca_n").Value==1,"transferencia para o pool nao e venda");var v=RugRisk.Judge(r,DateTime.UtcNow);Check(v.Evidence.Count==0&&v.Suspicions.Single().Contains("hipótese")&&v.Class==RugRisk.Suspect,"zero vendas e so suspeita");
     for(int i=0;i<8;i++)p.Swap(1100+i*10,false,i==0?100:10,RugPool.Who(i<4?0:i));p.Swap(1300,true,5,RugPool.Who(50));p.Swap(1303,false,5,RugPool.Who(50));p.Chain.Head=2000;SwapReader.Read(p.Key,500,2000,StudyPriority.Normal,100,false);head=SalesReader.Update(p.Key,l,1,StudyPriority.Normal);r=RugSound(SalesReader.Readings(l,head));
     Check(RugRow(r,"vendas_reais_n").Value==9&&RugRow(r,"vendedores_distintos_n").Value==6&&RugNear(RugRow(r,"vendas_reais_usd").Value,175)&&RugNear(RugRow(r,"maior_vendedor_pct").Value,100*130/175.0),"vendas somadas a partir de onde parou");Check(RugRow(r,"ultima_venda_min").Value>5&&RugRow(r,"ultima_venda_min").Value<5.5&&RugRow(r,"vendas_concentradas").Text=="sim"&&RugNear(RugRow(r,"vendas_ida_volta_pct").Value,100/9.0),"tempo desde a ultima, concentracao e ida e volta");
     int n=l.Sells;SalesReader.Update(p.Key,l,1,StudyPriority.Normal);Check(l.Sells==n,"o mesmo bloco nunca conta duas vezes");
     var poor=new SalesLedger();SwapReader.Reset();var alone=RugSound(SalesReader.Readings(poor,SalesReader.Update(p.Key,poor,8,StudyPriority.Normal)));Check(RugRow(alone,"vendedores_distintos_n").Value==6&&!RugRow(alone,"vendas_ida_volta_pct").Has,"sem a carteira das compras, ida e volta e desconhecida, nao zero");
     p.Chain.Lag=0;p.Chain.Head=9000;p.Chain.LogSpan=100;head=SalesReader.Update(p.Key,l,1,StudyPriority.Normal);r=RugSound(SalesReader.Readings(l,head));Check(RugRow(r,"vendas_reais_n").Coverage<.5&&RugRow(r,"vendas_reais_n").Trust==Trust.Low&&RugRow(r,"vendas_reais_n").Limits.Contains("faltam"),"leitura incompleta diz quanto falta");
    });
    var far=new RugPool();far.Launch(500,RugPool.Who(1),1000);far.Swap(900,false,5,RugPool.Who(3));OnChain(far,()=>{
     // The program was closed for hours: the nodes no longer have the events in the middle.
     var l=new SalesLedger();SalesReader.Update(far.Key,l,1,StudyPriority.Normal);var lp=new LpLedger();RugAudit(far,lp);Check(l.Sells==1&&lp.Origin,"antes da pausa");far.Chain.Head=60000;
     var r=RugSound(SalesReader.Readings(l,SalesReader.Update(far.Key,l,400,StudyPriority.Normal)));Check(l.Sells==0&&l.From>50000&&!RugRow(r,"vendas_reais_n").Has&&RugRow(r,"vendas_reais_n").Why.Contains("pausa")&&l.Earlier==1&&RugRow(r,"vendas_situacao").Text==SalesReader.Sold,"depois de horas fechado, a contagem recomeca, e a parte perdida nao vira zero vendas");var x=RugAudit(far,lp,RugPool.Who(1));Check(x.Ok&&!x.Whole&&RugNear(x.Pct(x.Wallets),100)&&RugRow(LpReader.Readings(x),"lp_remocoes_n").Limits.Contains("período"),"o dono e conferido na cadeia, e o historico fica incompleto");
    });
    var lost=new RugPool();for(int i=0;i<6;i++)lost.Swap(600+i,false,10,RugPool.Who(i));lost.From.Clear();OnChain(lost,()=>{var l=new SalesLedger();var r=RugSound(SalesReader.Readings(l,SalesReader.Update(lost.Key,l,1,StudyPriority.Normal)));Check(RugRow(r,"vendas_reais_n").Value==6&&!RugRow(r,"vendedores_distintos_n").Has&&!RugRow(r,"vendas_concentradas").Has,"sem a carteira, vendedores desconhecidos, nao zero");});
    OnChain(lost,()=>{lost.Chain.Fail=AskIssue.Limited;var l=new SalesLedger();var r=RugSound(SalesReader.Readings(l,SalesReader.Update(lost.Key,l,1,StudyPriority.Normal)));Check(r.Count==SalesReader.Keys.Length&&r.All(i=>i.State==ReadingState.Failed&&!i.Value.HasValue),"falha da rede nao vira zero vendas");});
   }finally{Swaps.Read=old;}
  }
  // No sale with everything read, no sale in the part that was read, and nothing read: three answers.
  static void RugSalesCover(){
   var old=Swaps.Read;Swaps.Read=SwapReader.Read;Func<RugPool,SalesLedger,List<StudyReading>> read=(p,l)=>RugSound(SalesReader.Readings(l,SalesReader.Update(p.Key,l,1,StudyPriority.Normal)));Func<List<StudyReading>,bool> hint=r=>RugRisk.Judge(r,DateTime.UtcNow).Suspicions.Any(s=>s.Contains("nenhuma venda"));
   Action<List<StudyReading>,string> blank=(r,what)=>{var i=RugRow(r,"vendas_reais_n");Check(!i.Has&&i.State==ReadingState.Unknown&&i.Why.Contains("na parte lida"),what);foreach(var k in new[]{"vendas_reais_usd","vendas_por_hora","vendedores_distintos_n","ultima_venda_min"})Check(!RugRow(r,k).Value.HasValue,what+": "+k);Check(RugRow(r,"vendas_situacao").Text==SalesReader.NonePart&&RugRow(r,"vendas_situacao").State==ReadingState.Estimated&&RugRow(r,"vendas_cobertura_pct").Value<100&&!hint(r)&&RugRisk.Judge(r,DateTime.UtcNow).Missing.Any(m=>m.Contains("vendas reais")),what+": situacao");};
   Func<RugPool> buys=()=>{var p=new RugPool();for(int i=0;i<12;i++)p.Swap(510+i*10,true,20,RugPool.Who(i));return p;};
   try{
    var all=buys();OnChain(all,()=>{var r=read(all,new SalesLedger());Check(RugRow(r,"vendas_reais_n").Value==0&&RugRow(r,"vendas_reais_n").State==ReadingState.Proven&&RugRow(r,"vendas_reais_n").Coverage==1&&RugRow(r,"vendas_situacao").Text==SalesReader.NoneWhole&&RugRow(r,"vendas_cobertura_pct").Value==100&&hint(r),"zero com o periodo inteiro lido");});
    // The node of the events is a few blocks behind, as the real ones are. The reading goes on in the next round, and until then the last blocks are not verified.
    var lag=buys();OnChain(lag,()=>{SpareChain.Now=new RugShort{Inner=SpareChain.Now,Last=980};var l=new SalesLedger();blank(read(lag,l),"alguns blocos de atraso");Check(RugRow(SalesReader.Readings(l,SalesReader.Update(lag.Key,l,1,StudyPriority.Normal)),"vendas_reais_n").Why.Contains("faltam 20 blocos"),"e diz quantos faltam");SpareChain.Now=((RugShort)SpareChain.Now).Inner;});
    // It stops in the middle, and the sale is in the part that was not read. Nobody says zero, and the next reading finds it.
    var cut=buys();cut.Swap(900,false,5,RugPool.Who(3));OnChain(cut,()=>{var l=new SalesLedger();var limits=SpareChain.Now;SpareChain.Now=new RugShort{Inner=limits,Last=800};var head=SalesReader.Update(cut.Key,l,1,StudyPriority.Normal);Check(!head.Ok,"leitura interrompida pede para continuar");var r=RugSound(SalesReader.Readings(l,head));blank(r,"interrompida");SpareChain.Now=limits;r=read(cut,l);Check(RugRow(r,"vendas_reais_n").Value==1&&RugRow(r,"vendas_reais_n").State==ReadingState.Proven,"a continuacao encontra a venda");});
    var some=buys();some.Swap(700,false,5,RugPool.Who(3));OnChain(some,()=>{SpareChain.Now=new RugShort{Inner=SpareChain.Now,Last=800};var r=read(some,new SalesLedger());var i=RugRow(r,"vendas_reais_n");Check(i.Value==1&&i.State==ReadingState.Estimated&&i.Coverage<1&&i.Trust==Trust.Low&&i.Limits.Contains("no mínimo"),"vendas em leitura parcial sao um minimo");});
    // A trade that cannot be read may be a sale.
    var odd=buys();odd.Event(odd.Pair,700,odd.Tx(700,0),RugPool.Words(5,5,0,0),SwapCodec.SwapV2);odd.Event(odd.Pair,701,odd.Tx(701,0),"0x12",SwapCodec.SwapV2);OnChain(odd,()=>{var l=new SalesLedger();var r=read(odd,l);Check(l.Illegible==2&&RugRow(r,"vendas_reais_n").Why.Contains("2 trocas"),"eventos ilegiveis contados");blank(r,"evento ilegivel");});
    var dust=new RugPool{V3=true};dust.Swap(600,true,5,RugPool.Who(1));dust.Event(dust.Pair,601,dust.Tx(601,0),RugPool.Words(5,0,1,1,5),SwapCodec.SwapV3);OnChain(dust,()=>{var l=new SalesLedger();read(dust,l);Check(l.Illegible==0&&l.Buys==1,"troca V3 de valor zero nao e evento ilegivel");});
    // The pause survives the file: the state is saved and read again.
    var js=new System.Web.Script.Serialization.JavaScriptSerializer();var far=buys();OnChain(far,()=>{var l=new SalesLedger();read(far,l);far.Chain.Head=60000;l=js.Deserialize<SalesLedger>(js.Serialize(l));var r=read(far,l);blank(r,"pausa longa");l=js.Deserialize<SalesLedger>(js.Serialize(l));blank(read(far,l),"a pausa continua registrada depois de reabrir");});
   }finally{Swaps.Read=old;}
  }
  sealed class RugShort:ISpareChain {
   public ISpareChain Inner;public long Last;public string Refusal(string s){return null;}public ChainAnswer Read(ChainRequest r){return Inner.Read(r);}
   public ChainLogs Logs(LogRequest r){if(r.From>Last)return new ChainLogs{Issue=AskIssue.Limited,Why="limite simulado"};long to=r.To;var x=Inner.Logs(new LogRequest{Study=r.Study,Address=r.Address,Priority=r.Priority,Topics=r.Topics,From=r.From,To=Math.Min(to,Last)});x.Complete=x.To==to;return x;}
  }
  static void RugClasses(){
   var now=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);Func<string,double?,string,ReadingState,StudyReading> i=(k,v,t,s)=>new StudyReading{Key=k,Value=v,Text=t,State=s,Source="x",Block=1,Limits="carteira",Operators=2};Func<StudyReading[],RugView> judge=a=>RugRisk.Judge(a,now);const ReadingState on=ReadingState.Proven,said=ReadingState.Declared;
   var none=judge(new StudyReading[0]);Check(none.Class==RugRisk.Blind&&none.Missing.Count==4&&none.Evidence.Count+none.Suspicions.Count==0,"sem dados: insuficiente, nunca seguro");
   var free=judge(new[]{i("lp_livre_pct",98,null,on),i("vendas_reais_n",3,null,on)});Check(free.Class==RugRisk.Movable&&free.Evidence.Count==1,"LP livre comprovada");
   var told=judge(new[]{i("lp_bloqueada_declarada_pct",0,null,said)});Check(told.Class==RugRisk.Suspect&&told.Evidence.Count==0&&told.Suspicions.Count==1,"declarado por API nunca e evidencia");
   var lie=judge(new[]{i("lp_bloqueada_declarada_pct",100,null,said),i("lp_bloqueada_pct",0,null,on),i("lp_queimada_pct",0,null,on)});Check(lie.Suspicions.Single().Contains("a cadeia mostra"),"API e cadeia discordam");
   var good=judge(new[]{i("lp_livre_pct",0,null,on),i("lp_bloqueada_pct",60,null,on),i("lp_queimada_pct",40,null,on),i("vendas_reais_n",9,null,on)});Check(good.Class==RugRisk.Quiet&&good.Favor.Count==1&&!good.Class.Contains("seguro"),"LP queimada e bloqueada: sem sinal conhecido");
   var end=judge(new[]{i("lp_livre_pct",0,null,on),i("lp_desbloqueio_utc",null,"2026-01-05T20:00:00Z",on),i("vendas_reais_n",9,null,on)});Check(end.Evidence.Single().Contains("24 horas"),"vencimento proximo");
   var fall=judge(new[]{i("liquidez_colapso",null,CollapseCase.Confirmed,on),i("lp_queimada_pct",100,null,on),i("lp_bloqueada_pct",0,null,on)});Check(fall.Class==RugRisk.Collapsed&&fall.Favor.Count==0,"colapso confirmado prevalece");
   // One operator, a wrong text with one operator, a strong fall and an old collapse: none of them is the class of a collapse.
   Func<string,ReadingState,int?,StudyReading> say=(t,s,n)=>new StudyReading{Key="liquidez_colapso",Text=t,State=s,Source="x",Block=1,Limits="x",Operators=n};foreach(var weakest in new[]{say(CollapseCase.OneFell,ReadingState.Estimated,1),say(CollapseCase.Partial,ReadingState.Estimated,1),say(CollapseCase.Split,ReadingState.Estimated,1),say(CollapseCase.Confirmed,on,1),say(CollapseCase.Confirmed,on,null)}){var v=judge(new[]{weakest});Check(v.Class!=RugRisk.Collapsed&&v.Evidence.Count==0&&RugRisk.Readings(v,null)[0].Trust!=Trust.High,"sem dois operadores nao ha colapso: "+weakest.Text);}
   Check(judge(new[]{say(CollapseCase.Strong,on,2)}).Class==RugRisk.Suspect,"queda forte nao e chamada de colapso");Check(judge(new[]{say(CollapseCase.Denied,on,2),i("colapso_confirmado_utc",null,"2026-01-04T00:00:00Z",on)}).Evidence.Single().Contains("antes"),"colapso anterior continua como evidencia");
   var half=i("vendas_reais_n",0,null,on);half.Coverage=.5;var poor=judge(new[]{i("lp_livre_pct",0,null,on),half,i("compras_reais_n",50,null,on)});Check(poor.Class==RugRisk.Blind&&poor.Suspicions.Count==0&&poor.Missing.Any(m=>m.Contains("em parte")),"cobertura parcial nao vira suspeita nem tranquilidade");
   var weak=judge(new[]{i("lp_maior_dono_pct",90,null,ReadingState.Estimated),i("criador_colapsos_n",3,null,on),i("bundle_pct",40,null,ReadingState.Estimated)});Check(weak.Evidence.Count==0&&weak.Suspicions.Count==3,"estimativa e historico sao suspeita");
   foreach(var v in new[]{none,free,told,good,fall,weak})RugSound(RugRisk.Readings(v,null));var missing=RugRisk.Readings(none,null);Check(!missing[0].Has&&missing[0].Why==RugRisk.Blind&&missing[3].Text.Contains("quem controla a LP"),"classe sem dados e desconhecida");
  }
 }
}
