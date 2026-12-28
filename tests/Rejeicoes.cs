// Qualidade das rejeicoes no Shadow: classificacao, acompanhamento leve, vagas e cobertura. So dados ficticios.
// Os cenarios vem de formatos vistos no diagnostico da build 521: pool esvaziado, alta antes do esvaziamento, imposto desconhecido e falta de vaga.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,Action> TestsRejeicoes(FakeNet net){return new Dictionary<string,Action>{{"rejeicoes cota da fonte",QuotaRules},{"rejeicoes cota simulada",QuotaSimulation},{"rejeicoes isolamento",()=>SpareIsolation(net)},{"rejeicoes classificacao",Kinds},{"rejeicoes auditoria do PR 18",Audit18},{"rejeicoes sem informacao futura",NoFuture},{"rejeicoes pool vazio",Emptied},{"rejeicoes registro e resumo",Records},{"rejeicoes sem vaga",()=>Census(net)},{"rejeicoes vagas e cobertura",()=>PlacesAndCoverage(net)}};}

  static readonly DateTime Rej0=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);
  // A refusal of the market filter, in a contract whose security was approved, unless the case changes it.
  static ShadowStudy Case(bool priced=true,bool cleared=true,string reason="Nenhum perfil: Momentum nao confirmado",bool light=false){
   var t=Safe(Quote(PoolA,1));t.Seen=t.SecuritySeen=DateTime.UtcNow;var a=ShadowStudy.Start(W,t,reason,ObservationResearch.CurrentEngine+"|teste",5,.06,.8,1,30,20,Rej0);if(!priced)a.Qty=null;a.LastQuote=Rej0;a.Trace=Rejections.Begin(t,reason,cleared,light);return a;
  }
  static int photo;
  static Token At(double minute,double price,double liquidity=50000,double volume=20000,bool same=false){var t=Quote(PoolA,price);t.Seen=Rej0.AddMinutes(minute);t.Liquidity=liquidity;t.Volume=volume;if(!same)photo++;t.Buys=50+photo;t.Sells=20;return t;}
  static void Feed(ShadowStudy a,Token t,bool empty=false){Rejections.Note(a,t,empty,t.Seen);a.Apply(empty?null:t,t.Seen);}
  // Every 30 seconds, as the complete study does, until the end of the two hours. skip = minutes without any answer.
  static RejectionVerdict Walk(ShadowStudy a,Func<double,double> price,Func<double,double> liquidity=null,Func<double,bool> skip=null){
   for(double m=.5;m<=121;m+=.5)if(skip==null||!skip(m))Feed(a,At(m,price(m),liquidity==null?50000:liquidity(m)));a.Apply(null,Rej0.AddMinutes(126));return Rejections.Judge(a);
  }
  static void Is(RejectionVerdict v,RejectionKind kind,string what,bool? partial=null){Check(v.Kind==kind&&(!partial.HasValue||v.Partial==partial),what+": "+Rejections.Name(v.Kind)+", "+v.Why+(v.Partial?" (parcial)":""));}

  static void Kinds(){
   Func<double,double> rise=m=>m<10?1:1.8,fall=m=>m<10?1:.6,flat=m=>1;
   Is(Walk(Case(),fall),RejectionKind.Correct,"stop antes do alvo",false);
   Is(Walk(Case(),flat),RejectionKind.Correct,"preco parado perde os custos",false);
   Is(Walk(Case(),m=>1.12),RejectionKind.Hypothetical,"ganho sem alvo");
   Is(Walk(Case(),rise),RejectionKind.Executable,"alvo confirmado com seguranca aprovada",false);
   Is(Walk(Case(),m=>m<10?1:m<40?1.8:.5),RejectionKind.Executable,"o que vem depois do alvo nao desfaz o alvo");
   Is(Walk(Case(),m=>m<10?.7:1.8),RejectionKind.Correct,"alvo depois do stop nao conta");
   // Each missing condition takes the case out of "executable".
   Is(Walk(Case(true,false),rise),RejectionKind.Hypothetical,"seguranca nao aprovada");
   Is(Walk(Case(true,true,"Permissoes nao verificadas: mint, blacklist"),rise),RejectionKind.Hypothetical,"rejeicao por dado pendente");
   Is(Walk(Case(),m=>m==10?1.8:1),RejectionKind.Hypothetical,"alvo em uma so cotacao");
   Is(Walk(Case(),rise,null,m=>m>4&&m<8),RejectionKind.Hypothetical,"intervalo sem preco antes do alvo",true);
   Is(Walk(Case(),rise,null,m=>m>40&&m<50),RejectionKind.Executable,"intervalo depois do alvo nao pesa",false);
   Is(Walk(Case(),fall,null,m=>m>4&&m<8),RejectionKind.Inconclusive,"intervalo antes do stop",true);
   Is(Walk(Case(false),fall),RejectionKind.Correct,"sem imposto, a queda bruta ja passa do stop");
   Is(Walk(Case(false),rise),RejectionKind.Missing,"sem imposto, a alta nao vira oportunidade");
   Is(Walk(Case(false),m=>1.12),RejectionKind.Missing,"terminou em alta sem imposto");
   Is(Walk(Case(false),m=>1.03),RejectionKind.Correct,"sem imposto, 3% de alta nao paga nem os outros custos");Is(Walk(Case(false),m=>1.33),RejectionKind.Missing,"33% brutos nao alcancam o alvo, mas terminam em alta");
   Is(Walk(Case(),m=>m<10?1:15),RejectionKind.Extreme,"extremo de alta");
   Is(Walk(Case(),m=>m<10?1:.001),RejectionKind.Extreme,"queda extrema com liquidez alta nao e pool vazio");
   var none=Case();none.Apply(null,Rej0.AddMinutes(126));Is(Rejections.Judge(none),RejectionKind.Missing,"nenhuma cotacao",true);
   var open=Case();Feed(open,At(1,1));Is(Rejections.Judge(open),RejectionKind.Pending,"antes das duas horas");
   var late=new ShadowStudy{Complete=true};Is(Rejections.Judge(late),RejectionKind.Inconclusive,"estudo antigo sem trilha");
   // Without activity a price proves nothing.
   var idle=Case();for(double m=.5;m<=121;m+=.5)Feed(idle,At(m,1.8,50000,0));idle.Apply(null,Rej0.AddMinutes(126));Check(!idle.Trace.TargetAt.HasValue&&Rejections.Judge(idle).Kind!=RejectionKind.Executable,"preco sem negocio nao alcanca alvo");
   // The same answer received again is not a second quote, and neither is an old copy that comes back.
   var copy=Case();var p=At(1,1.8);Feed(copy,p);for(int i=1;i<6;i++){var again=p.Copy();again.Seen=p.Seen.AddSeconds(15*i);Feed(copy,again);}Check(copy.Trace.TargetAt.HasValue&&!copy.Trace.ConfirmedAt.HasValue&&copy.Trace.Repeats==5,"copia nao confirma o alvo");
   var other=At(2.4,1.7);Feed(copy,other);Check(copy.Trace.ConfirmedAt==other.Seen,"cotacao diferente confirma");
   // Alerts and taxes learned later keep their own time.
   var live=Safe(Quote(PoolA,1));live.Honey=1;var trap=Case();Check(Rejections.Learn(trap,live,Rej0.AddMinutes(3)),"alerta novo");Is(Walk(trap,rise),RejectionKind.Security,"honeypot descoberto depois");Check(trap.Trace.AlertAt==Rej0.AddMinutes(3)&&trap.Trace.AlertWhy=="descoberto depois","hora do alerta");
   var tax=Case(false);Check(Rejections.Learn(tax,Safe(Quote(PoolA,1)),Rej0.AddMinutes(2))&&!tax.Qty.HasValue&&tax.Trace.LateQty>0,"imposto tardio fica separado do inicial");Is(Walk(tax,rise),RejectionKind.Hypothetical,"imposto conhecido depois nunca e executavel");
   var past=Case(false);Feed(past,At(1,1.8));Rejections.Learn(past,Safe(Quote(PoolA,1)),Rej0.AddMinutes(2));Is(Walk(past,m=>1),RejectionKind.Missing,"alvo anterior ao imposto conhecido");
   var foreign=Safe(Quote(PoolB,1));foreign.Honey=1;Check(!Rejections.Learn(Case(),foreign,Rej0),"outro pool nao ensina nada");
  }
  // Os quatro pontos da auditoria do PR 18, de 27/12/2026.
  static void Audit18(){
   Func<double,double> rise=m=>m<10?1:1.8;
   // 1. A target followed by a hole starts again: what happened in the hole is unknown.
   var hole=Case();for(double m=.5;m<=10;m+=.5)Feed(hole,At(m,rise(m)));Feed(hole,At(15,1.8));Check(hole.Trace.TargetAt==Rej0.AddMinutes(10)&&!hole.Trace.ConfirmedAt.HasValue,"cinco minutos sem dados: a primeira leitura de volta nao confirma o alvo");
   Feed(hole,At(15.5,1.8));Check(hole.Trace.ConfirmedAt==Rej0.AddMinutes(15.5),"a confirmacao recomeca depois da lacuna");Is(Walk(hole,rise,null,m=>m<16),RejectionKind.Hypothetical,"lacuna entre o alvo e a confirmacao nunca e executavel",true);
   Is(Walk(Case(),rise,null,m=>m>10&&m<15),RejectionKind.Hypothetical,"a mesma lacuna em um estudo inteiro",true);
   var last=Case();for(double m=.5;m<=10;m+=.5)Feed(last,At(m,rise(m)));Feed(last,At(120.5,1.8));last.Apply(null,Rej0.AddMinutes(126));Is(Rejections.Judge(last),RejectionKind.Hypothetical,"alvo, silencio e uma leitura no fim",true);
   // A frozen answer keeps arriving, but it says nothing new about the price: it is a hole too.
   var ice=Case();for(double m=.5;m<10;m+=.5)Feed(ice,At(m,1));var p=At(10,1.8);Feed(ice,p);for(int i=1;i<=10;i++){var again=p.Copy();again.Seen=p.Seen.AddSeconds(30*i);Feed(ice,again);}Feed(ice,At(15.5,1.8));Check(!ice.Trace.ConfirmedAt.HasValue,"cinco minutos da mesma foto tambem interrompem");Is(Walk(ice,rise,null,m=>m<16),RejectionKind.Hypothetical,"cotacao congelada entre o alvo e a confirmacao",true);
   Is(Walk(Case(),m=>m==10?1.8:m<20?1:m<30?.6:1.8),RejectionKind.Hypothetical,"stop entre o alvo e a confirmacao");
   Is(Walk(Case(),rise,null,m=>m>10.6&&m<16),RejectionKind.Executable,"lacuna depois da confirmacao nao pesa",false);
   // 2. A fall of more than 99% is not a rise seen before the pool was emptied.
   Func<double,double> pool=m=>m<22?50000:.05;var crash=Case();Is(Walk(crash,m=>m<20?1:.005,pool),RejectionKind.Correct,"queda acima de 99% seguida de esvaziamento",false);Check(!Rejections.Judge(crash).Why.Contains("alta")&&crash.Trace.CrashAt==Rej0.AddMinutes(20)&&!crash.Trace.SpikeAt.HasValue,"a queda nao e descrita como alta: "+Rejections.Judge(crash).Why);
   var spike=Case();Is(Walk(spike,m=>m<20?1:m<22?15:.0000001,pool),RejectionKind.Security,"alta extrema seguida de esvaziamento");Check(spike.Trace.SpikeAt==Rej0.AddMinutes(20)&&Rejections.Judge(spike).Why.StartsWith("alta vista em 20"),"hora da alta extrema: "+Rejections.Judge(spike).Why);
   var both=Case();Walk(both,m=>m<18?1:m<20?.005:m<21?15:.0000001,pool);Check(both.Trace.CrashAt==Rej0.AddMinutes(18)&&both.Trace.SpikeAt==Rej0.AddMinutes(20)&&Rejections.Judge(both).Kind==RejectionKind.Security,"os dois extremos guardam horas separadas");
   Check(Rejections.Judge(new ShadowStudy{Complete=true,Trace=new StudyTrace{CrashAt=Rej0,Readings=1}}).Why.Contains("queda"),"queda extrema sem pool vazio e descrita como queda");
   // 4. Partial coverage is another category, not a detail of the first one.
   Is(Walk(Case(),m=>1,m=>m<20?50000:.05,m=>m>10&&m<20),RejectionKind.Probable,"esvaziado com intervalo antes",true);Is(Walk(Case(),m=>1),RejectionKind.Correct,"cobertura completa",false);
  }
  // 3. The reconstruction of an old session uses only what was written before each study began.
  static void NoFuture(){
   Func<int,bool,Dictionary<string,string>> row=(sec,ok)=>new Dictionary<string,string>{{"data_utc",Rej0.AddSeconds(sec).ToString("o")},{"contrato",ok?"OK":"Pendente"}};var before=row(-40,false);
   Check(KnownAt(new[]{row(-90,true),before,row(3,true)},Rej0)==before,"vale a ultima decisao anterior, nao a de 3 s depois");Check(KnownAt(new[]{row(1,true),row(3,true)},Rej0)==null&&KnownAt(new Dictionary<string,string>[0],Rej0)==null,"sem decisao anterior fica desconhecido");Check(KnownAt(new[]{row(-400,true)},Rej0)==null,"decisao de mais de cinco minutos e meio antes nao prova o estado");Check(KnownAt(new[]{row(0,true)},Rej0)!=null,"a decisao do mesmo instante vale");
   string dir=NewFolder(),csv=Path.Combine(dir,"saida.csv");Func<double,string> at=m=>Rej0.AddMinutes(m).ToString("o");string id=CA+","+PoolA+","+Dex;
   File.WriteAllLines(Path.Combine(dir,"decisions.csv"),new[]{"data_utc,ca,par,dex,token,perfil,config,modo,tipo_pool,motivo_final,contrato,honeypot,mint,blacklist,cannot_sell_all,contrato_critico,buy_tax,sell_tax,preco,liquidez,mc,idade_pool_min,score,volume_5m",at(.05)+","+id+",X,"+W+",c,Auto paper,Pool com liquidez,Nenhum perfil,OK,0,0,0,0,False,1,1,1,50000,50000,30,60,1",at(130)+","+id+",X,"+W+",c,Auto paper,Pool com liquidez,Nenhum perfil,OK,0,0,0,0,False,1,1,1,50000,50000,30,60,1"});
   File.WriteAllLines(Path.Combine(dir,"shadow_trades.csv"),new[]{"data_utc,evento,id,perfil,ca,par,dex,token,motivo,config,experimento,inicio_utc,preco_inicial,liquidez_inicial,valor_hipotetico,gas,fee,slippage,tp,sl,buy_tax,sell_tax,qtd_estimada",at(0)+",Inicio hipotetico,s1,"+W+","+id+",X,Nenhum perfil: Momentum nao confirmado,c,,"+at(0)+",1,50000,5,.06,.8,1,30,20,1,1,4.8"});
   File.WriteAllLines(Path.Combine(dir,"execution.csv"),new[]{"data_utc,evento,ca"});File.WriteAllLines(Path.Combine(dir,"shadow_gaps.csv"),new[]{"data_utc,id"});
   File.WriteAllLines(Path.Combine(dir,"quotes.csv"),new[]{"ca,par,dex,fonte,cotacao_utc,preco,mc,liquidez,vol5m,buy5m,sell5m,variacao5m,contexto"}.Concat(Enumerable.Range(1,242).Select(i=>id+",DEX Screener (publico),"+at(i*.5)+","+(i<20?"1":"1.8")+",50000,50000,20000,"+(50+i)+",20,1,Shadow")));
   Check(OldRejections(dir,csv,null)==0,"ferramenta");var lines=File.ReadAllLines(csv);var head=lines[0].TrimStart('\uFEFF').Split(',');Check(lines.Length==2&&lines[1].Contains("Oportunidade perdida")&&lines[1].Contains("desconhecida")&&!lines[1].Contains("Potencialmente"),"seguranca aprovada so depois nao torna o caso executavel: "+lines[lines.Length-1]);
  }
  static void Emptied(){
   Func<double,double> flat=m=>1,rug=m=>m<20?1:.0000001,gone=m=>m<20?50000:.05;
   Is(Walk(Case(),rug,gone),RejectionKind.Correct,"pool esvaziado, sem alvo",false);Is(Walk(Case(false),rug,gone),RejectionKind.Correct,"vale sem imposto conhecido",false);
   Is(Walk(Case(),flat,gone),RejectionKind.Correct,"liquidez retirada com preco igual",false);
   Is(Walk(Case(),m=>m<5?1:m<20?1.8:.0000001,gone),RejectionKind.Security,"alvo so antes do esvaziamento");
   Is(Walk(Case(false),m=>m<5?1:m<20?1.8:.0000001,gone),RejectionKind.Security,"o mesmo sem imposto");
   Is(Walk(Case(),rug,gone,m=>m>10&&m<20),RejectionKind.Probable,"intervalo antes do esvaziamento",true);
   var a=Case();Feed(a,At(1,1));Feed(a,At(1.5,1,100));Feed(a,At(1.6,1,100));Feed(a,At(1.7,1,100));Check(!a.Trace.Drained.HasValue&&a.Trace.DrainReads==3,"tres leituras em 12 s nao bastam");Feed(a,At(2.6,1,100));Check(a.Trace.Drained==Rej0.AddMinutes(1.5),"confirmado, com a hora da primeira leitura");
   Feed(a,At(3,1,3000));Check(a.Trace.Drained.HasValue,"6% de volta nao e retorno");Feed(a,At(4,1,20000));Check(!a.Trace.Drained.HasValue&&a.Trace.DrainReads==0,"liquidez de volta desfaz");
   var b=Case();Feed(b,At(1,1));Feed(b,At(1.5,1,100));Feed(b,At(2,1));Feed(b,At(2.5,1,100));Feed(b,At(3,1,100));Check(!b.Trace.Drained.HasValue&&b.Trace.DrainFirst==Rej0.AddMinutes(2.5),"leituras interrompidas recomecam");
   // Light studies see a few windows: two empty readings far apart, with no return, are enough at the end, and one is not.
   foreach(bool twice in new[]{false,true}){var l=Case(true,true,"Nenhum perfil: Momentum nao confirmado",true);Feed(l,At(5.5,1.8));Feed(l,At(15.5,1.8));if(twice)Feed(l,At(62,.0000001,.05));Feed(l,At(121,.0000001,.05));l.Apply(null,Rej0.AddMinutes(126));Is(Rejections.Judge(l),twice?RejectionKind.Security:RejectionKind.Hypothetical,twice?"duas leituras vazias":"uma leitura vazia");if(!twice)Check(Rejections.Judge(l).Why.Contains("pool vazio"),"a ressalva aparece");}
   // The pair that disappears from the source.
   var c=Case();for(int i=0;i<20;i++)Rejections.Absent(c,Rej0.AddMinutes(i));Check(!c.Trace.Drained.HasValue,"ausencia sozinha nao prova nada");Feed(c,At(21,1,100));Rejections.Absent(c,Rej0.AddMinutes(22));Rejections.Absent(c,Rej0.AddMinutes(23));Check(!c.Trace.Drained.HasValue,"ainda dentro de cinco minutos");Rejections.Absent(c,Rej0.AddMinutes(26.5));Check(c.Trace.Drained.HasValue&&c.Trace.ByAbsence,"vazio e depois ausente por cinco minutos");
   var zero=Case();for(int i=0;i<4;i++){var t=At(1+i,1);t.Price=null;t.Liquidity=0;Feed(zero,t,true);}Check(zero.Trace.Drained==Rej0.AddMinutes(1)&&zero.Samples==0,"liquidez zero sem preco conta como pool vazio, nao como cotacao");
   // A released study is asked only in the windows.
   Check(Rejections.Due(a,Rej0.AddMinutes(7.5)),"estudo comum sempre");Check(!Rejections.Due(zero,Rej0.AddMinutes(9))&&Rejections.Due(zero,Rej0.AddMinutes(16)),"vazio so nas janelas");
   var light=Case(true,true,"x",true);Check(!Rejections.Due(light,Rej0.AddMinutes(1))&&Rejections.Due(light,Rej0.AddMinutes(5.5))&&!Rejections.Due(light,Rej0.AddMinutes(8)),"leve so nas janelas");
  }
  static void Records(){
   Func<double,double> rise=m=>m<10?1:1.8;var a=Case();Walk(a,rise);var r=RejectionRecord.Of(a,Rej0.AddMinutes(126));Check(r.Value==RejectionKind.Executable&&r.TargetMin==10&&r.ConfirmedMin==10.5&&r.Net30>30&&r.Liquidity120==50000&&!r.DrainedMin.HasValue&&r.Cells().Length==RejectionRecord.Header.Split(',').Length,"registro completo: "+r.TargetMin+" "+r.ConfirmedMin+" "+r.Cells().Length);
   // Saved and read back in the middle: nothing is lost and the outcome is the same.
   var ser=new System.Web.Script.Serialization.JavaScriptSerializer();var half=Case();for(double m=.5;m<60;m+=.5)Feed(half,At(m,rise(m)));half=ser.Deserialize<ShadowStudy>(ser.Serialize(half));for(double m=60;m<=121;m+=.5)Feed(half,At(m,rise(m)));half.Apply(null,Rej0.AddMinutes(126));var kept=RejectionRecord.Of(half,Rej0);Check(kept.Kind==r.Kind&&kept.TargetMin==r.TargetMin&&!half.Trace.GapAt.HasValue,"reinicio no meio: "+kept.Why);
   string dir=NewFolder(),path=Path.Combine(dir,"rejeicoes.ndjson");Directory.CreateDirectory(dir);RejectionFile.Add(path,r);File.AppendAllText(path,"{\"Id\":\"cort");RejectionFile.Add(path,kept);int bad;var back=RejectionFile.Read(path,Rej0.AddDays(1),out bad);Check(back.Count==2&&bad==1&&back[0].Why==r.Why,"linha cortada nao leva a seguinte: "+back.Count+" "+bad);
   File.WriteAllText(path,"");RejectionFile.Add(path,r);Check(RejectionFile.Read(path,Rej0.AddDays(9),out bad).Count==0&&new FileInfo(path).Length==0,"registros de mais de sete dias saem");Directory.Delete(dir,true);
   // One pool, one vote. The first complete study wins over a light one; the same name in another contract is another pool.
   Func<string,string,RejectionKind,bool,int,RejectionRecord> rec=(ca,name,kind,light,min)=>new RejectionRecord{Id=ca+min,CA=ca,Pair=PoolA,Dex=Dex,Symbol=name,Kind=kind.ToString(),Light=light,Started=Rej0.AddMinutes(min),Gate="Filtro estrategico"};
   var s=RejectionSummary.Of(new[]{rec(CA,"量子狗",RejectionKind.Inconclusive,true,0),rec(CA,"量子狗",RejectionKind.Correct,false,5),rec(CA,"量子狗",RejectionKind.Executable,false,140),rec(Other,"量子狗",RejectionKind.Security,true,0)},3,2);
   Check(s.Pools.Length==2&&s.Studies==4&&s.Repeated==2&&s.Count(RejectionKind.Correct)==1&&s.Count(RejectionKind.Executable)==0&&s.Count(RejectionKind.Security,true)==1&&s.Count(RejectionKind.Uncovered)==3&&s.Total==5&&s.Running==2,"cada pool conta uma vez, nomes iguais nao se juntam");
   var rows=RejectionRows(s);Check(rows.Count==9&&rows.Sum(x=>(int)x.Cells[1])==5&&rows.Select(x=>x.Cells[0]).Distinct().Count()==9,"nove categorias, sem sobra");Check(RejectionRows(new RejectionSummary()).All(x=>(string)x.Cells[2]==Fmt.None),"sem amostra nao ha parte");
  }
  void DemoRejections(){
   var r=new Random(9);var kinds=new[]{RejectionKind.Correct,RejectionKind.Correct,RejectionKind.Correct,RejectionKind.Correct,RejectionKind.Security,RejectionKind.Security,RejectionKind.Inconclusive,RejectionKind.Missing,RejectionKind.Hypothetical,RejectionKind.Extreme};
   var why=new[]{"Nenhum perfil: Momentum nao confirmado","Nenhum perfil: Volume 5m abaixo de 150","Permissoes nao verificadas: mint, blacklist","Nenhum perfil: Liquidez abaixo de 3000","Nenhum perfil: Oportunidade abaixo de 35","Distribuicao insuficiente: Top EOA 44%"};
   for(int i=0;i<240;i++)rejections.Add(new RejectionRecord{By=i%5==0?null:new Dictionary<string,string>{{PortfolioRules.Shared,i%2==0?"Momentum":""}},Reason=why[i%6],Build=i%2==0?"523":BuildNumber,Free=r.Next(-60,10),Raw120=r.Next(-60,20),Peak=r.Next(0,45),PeakMin=r.Next(1,90),Low=-r.Next(1,70),Result=i%3==0?(double?)null:r.Next(4)==0?31:-21-r.Next(9),Id="demo"+i,CA="0x"+i.ToString("x").PadLeft(40,'0'),Pair=PoolA,Dex=Dex,Symbol="DEMO",Engine=ObservationResearch.CurrentEngine,Rules=Rejections.Version,Kind=(i==7?RejectionKind.Executable:kinds[r.Next(kinds.Length)]).ToString(),Light=r.Next(3)>0,Started=DateTime.UtcNow.AddHours(-9),Ended=DateTime.UtcNow.AddHours(-7)});
   foreach(var x in rejections.Where(x=>x.Light&&x.Value==RejectionKind.Correct)){x.Kind=RejectionKind.Probable.ToString();x.Partial=true;}
   for(int i=0;i<12;i++)coverage["demo"+i]=new CoverageRow{Refused=true};
   foreach(var t in tokens.Values.Where(x=>PoolIdentity.Executable(x)).Take(14).ToArray())ViewBook(W,()=>TryShadow(W,t,"Nenhum perfil: Momentum nao confirmado"));
  }
  Token Refusal(int i){var t=Safe(Quote(PoolA,1));t.Address="0x"+i.ToString("x").PadLeft(40,'0');t.Pair="0x"+(i+50000).ToString("x").PadLeft(40,'0');t.Permission.Address=t.Address;return t;}
  // The study turned on, with the source already measured for more than a minute and nobody else asking.
  void SpareOn(){Prefs.LightFollow=true;spare=new SpareQuota();long sent,bad;PublicApi.DexUse(out sent,out bad);var now=DateTime.UtcNow;foreach(int s in new[]{90,45,1})spare.See(now.AddSeconds(-s),sent,bad);}
  static void QuotaRules(){
   var t=new DateTime(2030,1,1,0,0,0,DateTimeKind.Utc);Func<int,int,SpareQuota> with=(perMinute,bad)=>{var q=new SpareQuota();for(int s=0;s<=120;s+=15)q.See(t.AddSeconds(s-120),1000+perMinute*s/60,s<60?0:bad);return q;};
   Check(new SpareQuota().Refusal(t,0)!=null,"sem medida nao consulta");var young=new SpareQuota();young.See(t.AddSeconds(-30),5,0);young.See(t,5,0);Check(young.Refusal(t,0)!=null,"menos de um minuto medido nao basta");
   Check(with(20,0).Used(t)==20&&with(20,0).Refusal(t,1)==null&&with(35,0).Refusal(t,1)==null,"com folga consulta: "+with(20,0).Used(t));Check(with(36,0).Refusal(t,1).Contains("posições")&&with(200,0).Refusal(t,0)!=null,"a reserva nunca e usada");
   Check(with(12,0).Refusal(t,30)==null&&with(12,0).Refusal(t,31)!=null&&with(0,0).Refusal(t,61)!=null,"mais posicoes, reserva maior");Check(with(5,1).Refusal(t,0).Contains("falhou"),"falha recente da fonte para o estudo");
   var a=with(5,0);a.Take(t);Check(a.Used(t)==6&&a.Refusal(t.AddSeconds(59),0)!=null,"uma por minuto, e a propria conta");
   var b=with(5,0);b.Limited(t);for(int s=15;s<=3700;s+=15)b.See(t.AddSeconds(s),2000,0);Check(b.Refusal(t.AddMinutes(1),0).Contains("uma hora")&&b.Refusal(t.AddSeconds(3700),0)==null,"um limite: uma hora parado");b.Limited(t.AddSeconds(3700));Check(b.Refusal(t.AddHours(9),0).Contains("reabrir"),"dois limites: parado ate reabrir");
   var c=with(5,0);c.See(t.AddMinutes(5),1005,0);Check(c.Refusal(t.AddMinutes(5),0)!=null,"computador suspenso: mede outra vez");var d=with(5,0);d.See(t.AddSeconds(15),3,0);Check(d.Refusal(t.AddSeconds(15),0)!=null,"contador reiniciado: mede outra vez");
  }
  // A source that refuses the request number 61 of any minute. The same days of requests of the program, with and without the study.
  static void QuotaSimulation(){
   var random=new Random(526);int asked=0,extra=0,refusedWith=0,refusedAlone=0,busy=0,days=40;
   for(int day=0;day<days;day++){
    var t0=new DateTime(2030,1,1,0,0,0,DateTimeKind.Utc);int positions=random.Next(0,70);int load=random.Next(0,8);var needs=new List<int>(); // seconds of each request of the program, for three hours
    for(int s=0;s<10800;s++){if(s%600==0)load=Math.Max(0,Math.Min(12,load+random.Next(-2,3)));if(s%5==0)for(int i=0;i<(positions+29)/30;i++)needs.Add(s);if(s%15==0)for(int i=0;i<load/2;i++)needs.Add(s+random.Next(0,3));if(s%60==0)for(int i=0;i<load;i++)needs.Add(s+random.Next(0,10));}
    foreach(bool study in new[]{false,true}){
     var quota=new SpareQuota();var window=new Queue<int>();long sent=0,bad=0;int at=0;var list=needs.OrderBy(x=>x).ToArray();Func<int,bool> server=s=>{while(window.Count>0&&s-window.Peek()>=60)window.Dequeue();if(window.Count>=60)return false;window.Enqueue(s);return true;};
     for(int s=0;s<10800;s++){while(at<list.Length&&list[at]<=s){at++;sent++;if(!server(s)){bad++;if(study)refusedWith++;else refusedAlone++;}}
      if(!study||s%15!=7)continue;quota.See(t0.AddSeconds(s),sent,bad);if(quota.Refusal(t0.AddSeconds(s),positions)!=null){busy++;continue;}quota.Take(t0.AddSeconds(s));asked++;if(!server(s)){extra++;quota.Limited(t0.AddSeconds(s));}}
    }
   }
   Console.WriteLine("  "+days+" simulacoes de 3 h: "+asked+" consultas do estudo, "+extra+" limitadas; consultas do programa recusadas: "+refusedAlone+" sem o estudo, "+refusedWith+" com ele; "+busy+" vezes o estudo cedeu");
   Check(asked>500&&extra==0&&refusedAlone>0&&refusedWith==refusedAlone,"o estudo nao tira nenhuma consulta do programa: "+asked+" "+extra+" "+refusedAlone+" "+refusedWith);
  }
  // The limit is caused by the study itself: the monitor of the positions goes on asking and pricing.
  static void SpareIsolation(FakeNet net){
   net.ResetChain();net.Pools.Clear();PublicApi.ResetLimits();using(var f=Open(NewFolder())){
    foreach(var t in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer})t.Stop();Check(!f.Prefs.LightFollow&&!new UiPrefs().Clean().LightFollow,"desligado por padrao");
    Action<int,int> refuse=(from,to)=>f.ViewBook(W,()=>{for(int i=from;i<=to;i++)f.TryShadow(W,f.Refusal(i),"Nenhum perfil: Momentum nao confirmado");});refuse(1,60);Check(f.shadows.Count==48&&f.census.Count==0&&f.RejectionNow().Uncovered==12,"desligado: ninguem entra e a falta aparece: "+f.census.Count+" "+f.RejectionNow().Uncovered);
    f.SpareOn();refuse(49,60);Check(f.census.Count==12,"ligado: os sem vaga entram");Action due=()=>{foreach(var a in f.census.Take(3)){a.Started=a.LastQuote=DateTime.UtcNow.AddMinutes(-5.2);a.LastAttempt=DateTime.MinValue;}};
    f.Prefs.LightFollow=false;due();int calls=net.Count("dexscreener");Wait(f.FollowCensus());Check(net.Count("dexscreener")==calls,"desligar para as consultas de quem ja estava na lista");
    f.SpareOn();due();long sent,bad,sent2,bad2;PublicApi.DexUse(out sent,out bad);var clock=WorldClock.Now-DateTime.UtcNow;net.Limited.Add("dexscreener");calls=net.Count("dexscreener");Wait(f.FollowCensus());net.Limited.Clear();PublicApi.DexUse(out sent2,out bad2);
    Check(net.Count("dexscreener")==calls+1&&f.spare.Limits==1&&!PublicApi.Pressed(DateTime.UtcNow)&&sent2==sent&&bad2==bad,"429 do estudo: a pausa das posicoes nao comeca e a saude da fonte nao muda");
    net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});var batch=PublicApi.FetchQuoteBatch(new[]{CA});Check(batch.Rows.Count==1&&batch.Failed.Count==0,"logo depois do 429 do estudo, a posicao tem preco");
    due();calls=net.Count("dexscreener");Wait(f.FollowCensus());Check(net.Count("dexscreener")==calls&&f.CensusYields(DateTime.UtcNow).Contains("uma hora"),"depois do proprio 429 o estudo para: "+f.CensusYields(DateTime.UtcNow));
    // Before this change the study used the common request, and its limit stopped the positions too.
    net.Limited.Add("dexscreener");PublicApi.FetchQuoteBatch(new[]{f.census[0].Address});net.Limited.Clear();Check(PublicApi.FetchQuoteBatch(new[]{CA}).Failed.Count==1,"o defeito que havia: um 429 no caminho comum deixa a posicao sem preco");PublicApi.ResetLimits();
    f.SpareOn();f.monitoring=true;Check(f.CensusYields(DateTime.UtcNow).Contains("monitor"),"o monitor passa primeiro");f.monitoring=false;Check(f.CensusYields(DateTime.UtcNow)==null,"livre outra vez: "+f.CensusYields(DateTime.UtcNow));f.closing=true;
   }net.Pools.Clear();
  }
  static void Census(FakeNet net){
   net.ResetChain();net.Pools.Clear();string data=NewFolder();DiagnosticsLog.Init(Path.Combine(data,"registros"));string home=NewFolder();
   using(var f=Open(home)){
    foreach(var t in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer})t.Stop();string before=State(f);
    f.SpareOn();f.ViewBook(W,()=>{for(int round=0;round<3;round++)for(int i=1;i<=70;i++)f.TryShadow(W,f.Refusal(i),"Nenhum perfil: Momentum nao confirmado");});
    Check(f.shadows.Count==48&&f.census.Count==22&&f.census.All(a=>a.Trace.Light)&&f.shadows.All(a=>!a.Trace.Light)&&f.shadowRefused.Count==22,"22 sem vaga passam ao acompanhamento leve, uma vez cada: "+f.shadows.Count+" "+f.census.Count);
    var one=f.census[0];net.Pools.Add(new FakePool{CA=one.Address,Pair=one.Pair,Price=1});int calls=net.Count("dexscreener");f.SpareOn();Wait(f.FollowCensus());Check(net.Count("dexscreener")==calls,"fora da janela nada e consultado");
    /* five only: the local server of Windows refuses more than 260 characters between slashes, which the real source accepts */foreach(var a in f.census.Take(5))a.Started=a.LastQuote=DateTime.UtcNow.AddMinutes(-5.2);calls=net.Count("dexscreener");f.SpareOn();Wait(f.FollowCensus());
    Check(net.Count("dexscreener")==calls+1&&one.Raw.ContainsKey("5")&&one.Trace.Readings==1&&f.census.Count(a=>a.Trace.Readings>0)==1,"uma consulta para os cinco, so o par certo e medido: "+(net.Count("dexscreener")-calls));
    Check(State(f)==before&&f.queues.Count==0&&f.watches.Count==0&&f.trackedQuotes.Count==0&&f.tokens.Count==0,"carteiras, filas e cotacoes do motor nao mudam");
    // A source that fails says nothing about the pool.
    var two=f.census[1];two.Trace.DrainReads=1;two.Trace.DrainFirst=DateTime.UtcNow.AddMinutes(-20);two.LastAttempt=DateTime.MinValue;net.Down.Add("dexscreener");f.SpareOn();Wait(f.FollowCensus());net.Down.Clear();Check(two.Trace.DrainReads==1,"falha da fonte nao conta como pool ausente");two.LastAttempt=DateTime.MinValue;PublicApi.ResetLimits();f.SpareOn();Wait(f.FollowCensus());Check(two.Trace.DrainReads==2,"resposta sem o par conta: "+two.Trace.DrainReads);
    // The positions come first: after a limit of the source this study stops asking, and also while the monitor fails with a position open.
    f.SpareOn();net.Limited.Add("dexscreener");PublicApi.FetchQuoteBatch(new[]{one.Address});net.Limited.Clear();var hit=DateTime.UtcNow;Check(PublicApi.Pressed(hit)&&PublicApi.Pressed(hit.AddMinutes(9))&&!PublicApi.Pressed(hit.AddMinutes(13)),"depois de um limite da fonte, espera");two.LastAttempt=DateTime.MinValue;calls=net.Count("dexscreener");f.SpareOn();Wait(f.FollowCensus());Check(net.Count("dexscreener")==calls&&two.LastAttempt==DateTime.MinValue,"nada e consultado nem marcado na espera");
    PublicApi.ResetLimits();f.monitorFailures=1;f.SpareOn();hit=DateTime.UtcNow;Check(f.CensusYields(hit)==null,"falha do monitor sem posicao nao muda nada: "+f.CensusYields(hit));f.books[W].Positions.Add(new Position{Address=one.Address});Check(f.CensusYields(hit)!=null,"posicao aberta e monitor falhando: cede a vez");f.monitorFailures=0;Check(f.CensusYields(hit)==null,"monitor de volta");f.books[W].Positions.Clear();
    f.SaveCensus();one.Started=DateTime.UtcNow.AddMinutes(-126);f.SpareOn();Wait(f.FollowCensus());Check(f.census.Count==21&&f.rejections.Count==1&&f.rejections[0].Light&&File.Exists(f.RejectionPath()),"terminado sai da lista e vai para o registro");
    f.ViewBook(W,()=>{var t=f.Refusal(0);t.Address=t.Permission.Address=one.Address;t.Pair=one.Pair;f.TryShadow(W,t,"Nenhum perfil: Momentum nao confirmado");});Check(f.census.Count==21,"o mesmo contrato nao recomeca logo depois");
    var now=f.RejectionNow();Check(now.Pools.Length==1&&now.Running==69&&now.Uncovered==0,"resumo sem contar ninguem duas vezes: "+now.Pools.Length+" "+now.Running+" "+now.Uncovered);
    f.ViewBook(W,()=>{for(int i=100;i<500;i++)f.TryShadow(W,f.Refusal(i),"Nenhum perfil: Momentum nao confirmado");});Check(f.census.Count==CensusLimit&&f.RejectionNow().Uncovered==400-(CensusLimit-21),"o excedente aparece como sem acompanhamento: "+f.RejectionNow().Uncovered);f.SaveCensus();f.SaveShadows();f.closing=true;
   }
   using(var f=Open(home)){Check(f.census.Count==CensusLimit&&f.rejections.Count==1&&f.shadows.Count==48,"acompanhamentos e registros voltam depois de reiniciar: "+f.census.Count+" "+f.rejections.Count);f.closing=true;}
   File.WriteAllText(Path.Combine(home,"shadow-censo.json"),"{quebrado");foreach(var bak in Directory.GetFiles(home,"shadow-censo.json.*").Where(x=>!x.EndsWith(".json",StringComparison.Ordinal)))File.Delete(bak);
   using(var f=Open(home)){Check(f.censusFault&&!f.storageFault&&!f.shadowFault&&f.shadows.Count==48,"arquivo ilegivel suspende so o acompanhamento leve");f.closing=true;}
   DiagnosticsLog.Close();Directory.Delete(data,true);net.Pools.Clear();
  }
  static void PlacesAndCoverage(FakeNet net){
   net.ResetChain();net.Pools.Clear();using(var f=Open(NewFolder())){
    foreach(var t in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer})t.Stop();f.SpareOn();const string why="Nenhum perfil: Momentum nao confirmado";
    f.ViewBook(W,()=>{for(int i=1;i<=50;i++)f.TryShadow(W,f.Refusal(i),why);});Check(f.shadows.Count==48&&f.UsedPlaces()==48,"48 vagas comuns");
    for(int i=0;i<10;i++)f.shadows[i].Trace.Drained=DateTime.UtcNow;Check(f.UsedPlaces()==38,"pool vazio devolve a vaga");f.ViewBook(W,()=>{for(int i=60;i<80;i++)f.TryShadow(W,f.Refusal(i),why);});Check(f.shadows.Count==58&&f.UsedPlaces()==48,"dez contratos novos entram e os vazios continuam medidos: "+f.shadows.Count);
    // Outside the sample, by reason, and never counted as lack of places.
    f.ViewBook(W,()=>{var curve=f.Refusal(200);curve.Dex="fourmeme";curve.Pair=curve.Address+":4meme";f.TryShadow(W,curve,"Cotacao: Curva Four.meme (somente pesquisa)");var big=f.Refusal(201);f.TryShadow(W,big,"Nenhum perfil: Market cap acima do maximo");var weak=f.Refusal(202);weak.Liquidity=100;weak.Volume=0;weak.Change=-5;weak.Buys=0;weak.Sells=5;f.TryShadow(W,weak,why);});
    var cells=f.CoverageCells();var names=CoverageHeader.Split(',');Check(cells.Length==names.Length,"colunas da cobertura");Func<string,int> of=name=>Convert.ToInt32(cells[Array.IndexOf(names,name)]);
    Check(of("pools_rejeitados")==73&&of("fora_da_amostra")==3&&of("fora_curva_ou_sem_pool")==1&&of("fora_mc_ou_idade")==1&&of("fora_nota_baixa")==1&&of("dentro_da_amostra")==70&&of("com_estudo_completo")==58&&of("so_leve")==12&&of("sem_acompanhamento")==0&&of("ja_ficaram_sem_vaga")==12,"cada contrato em um lugar so: "+string.Join(" ",cells.Take(12)));
    Check(of("estudos_iniciados")==58&&of("estudos_com_imposto_no_inicio")==58&&of("vagas_liberadas_pool_vazio")==10,"contadores da sessao inteira, nao so dos ativos");
    // A token already bought is not a refusal, even when the setup is the rule that answers first.
    int n=f.shadows.Count,m=f.census.Count;f.books[W].Positions.Add(new Position{Address=f.Refusal(300).Address,Symbol="X",Cost=5,Qty=1});f.ViewBook(W,()=>f.TryShadow(W,f.Refusal(300),"Sem setup da estrategia selecionada"));Check(f.shadows.Count==n&&f.census.Count==m,"posicao aberta nao vira estudo de rejeicao");f.books[W].Positions.Clear();
    f.books[W].History.Add(new Trade{Side="Compra virtual",Address=f.Refusal(301).Address,Time=DateTime.UtcNow});f.ViewBook(W,()=>f.TryShadow(W,f.Refusal(301),why));Check(f.shadows.Count==n&&f.census.Count==m,"nem contrato ja operado");f.books[W].History.Clear();
    string stage=NewFolder();Directory.CreateDirectory(stage);f.WriteRejections(stage);Check(File.ReadAllLines(Path.Combine(stage,"shadow_cobertura.csv")).Length==2&&File.ReadAllLines(Path.Combine(stage,"rejeicoes_resumo.csv")).Length==10,"arquivos do diagnostico");Directory.Delete(stage,true);
    f.Go("Laboratório",4);f.RenderShadow();Check(f.rejectGrid.RowCount==9,"tabela na tela");f.closing=true;
   }
  }

  // ---- The same rules over the logs of a diagnostic: Testes.exe --rejeicoes <session folder> <output.csv> [start UTC]
  // The complete studies are fed with the quotes of the follow-up. The contracts left without a place are fed with every quote of the logs, as a light study.
  static IEnumerable<Dictionary<string,string>> LogRows(string dir,string name){
   foreach(var file in Directory.GetFiles(dir,name+"*.csv").Where(p=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(p),"^"+name+@"(-\d+)?\.csv$")).OrderBy(p=>p.Length).ThenBy(p=>p,StringComparer.Ordinal))using(var r=new StreamReader(file)){
    string[] head=null;var cells=new List<string>();var b=new System.Text.StringBuilder();bool quoted=false;int c;
    while((c=r.Read())>=0){char ch=(char)c;if(quoted){if(ch=='"'){if(r.Peek()=='"'){b.Append('"');r.Read();}else quoted=false;}else b.Append(ch);continue;}if(ch=='"')quoted=true;else if(ch==','){cells.Add(b.ToString());b.Clear();}else if(ch=='\n'){cells.Add(b.ToString());b.Clear();if(head==null)head=cells.ToArray();else if(cells.Count==head.Length){var row=new Dictionary<string,string>();for(int i=0;i<head.Length;i++)row[head[i].TrimStart('\uFEFF')]=cells[i];yield return row;}cells.Clear();}else if(ch!='\r')b.Append(ch);}
   }
  }
  // The state of a contract when a study began: the last decision written until then. Decisions are written again every five minutes, so an older one proves nothing.
  // Null = unknown. A later decision is never used, not even by one second.
  internal static Dictionary<string,string> KnownAt(IEnumerable<Dictionary<string,string>> rows,DateTime began){
   Func<Dictionary<string,string>,DateTime> at=r=>DateTime.Parse(r["data_utc"],CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal);
   return rows.Where(r=>at(r)<=began&&(began-at(r)).TotalSeconds<=330).OrderBy(at).LastOrDefault();
  }
  internal static int OldRejections(string dir,string output,string from){
   var inv=CultureInfo.InvariantCulture;Func<string,double?> num=s=>{double v;return double.TryParse((s??"").TrimStart('\''),NumberStyles.Float,inv,out v)?(double?)v:null;};Func<string,DateTime> when=s=>DateTime.Parse(s,inv,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal);Func<Dictionary<string,string>,string> key=r=>ObservationResearch.Key(r["ca"],r["par"],r["dex"]);
   var start=from==null?DateTime.MinValue:when(from);var decisions=new Dictionary<string,List<Dictionary<string,string>>>(StringComparer.OrdinalIgnoreCase);DateTime end=DateTime.MinValue;foreach(var r in LogRows(dir,"decisions")){var at=when(r["data_utc"]);if(at>end)end=at;if(at<start)continue;List<Dictionary<string,string>> l;if(!decisions.TryGetValue(key(r),out l))decisions[key(r)]=l=new List<Dictionary<string,string>>();l.Add(r);}
   var bought=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);foreach(var r in LogRows(dir,"execution"))if(r["evento"]=="Executada"&&!bought.ContainsKey(r["ca"]))bought[r["ca"]]=when(r["data_utc"]);
   Func<Dictionary<string,string>,bool> bad=r=>r["honeypot"]=="1"||r["cannot_sell_all"]=="1"||r["contrato_critico"]=="True";
   Func<Dictionary<string,string>,Token> live=r=>{var now=DateTime.UtcNow;var t=new Token{Address=r["ca"],Pair=r["par"],Dex=r["dex"],Symbol=r["token"],Source="DEX Screener (publico)",SecuritySeen=now,Honey=(int?)num(r["honeypot"]),Mint=(int?)num(r["mint"]),Blacklist=(int?)num(r["blacklist"]),CannotSell=(int?)num(r["cannot_sell_all"]),BuyTax=num(r["buy_tax"]),SellTax=num(r["sell_tax"]),Price=num(r["preco"]),Liquidity=num(r["liquidez"]),MC=num(r["mc"]),Age=num(r["idade_pool_min"])};if(bad(r)&&t.Honey!=1)t.Honey=1;return t;};
   var studies=new List<KeyValuePair<ShadowStudy,bool>>();int held=0,unknown=0;Action<ShadowStudy,Dictionary<string,string>,bool> add=(a,d,light)=>{if(bought.ContainsKey(a.Address)&&bought[a.Address]<=a.Started){held++;return;}if(d==null){unknown++;a.Trace=Rejections.Begin(new Token{Address=a.Address,Pair=a.Pair,Dex=a.Dex},a.Reason,null,light);a.Trace.Score=a.Trace.Age=a.Trace.MC=null;studies.Add(new KeyValuePair<ShadowStudy,bool>(a,light));return;}var t=live(d);a.Trace=Rejections.Begin(t,a.Reason,d["contrato"]=="OK",light);a.Trace.Score=num(d["score"]);if(a.Trace.AlertAt.HasValue)a.Trace.AlertAt=a.Started;studies.Add(new KeyValuePair<ShadowStudy,bool>(a,light));};
   foreach(var r in LogRows(dir,"shadow_trades").Where(r=>r["evento"]=="Inicio hipotetico"&&when(r["data_utc"])>=start)){
    List<Dictionary<string,string>> l;if(!decisions.TryGetValue(key(r),out l))decisions[key(r)]=l=new List<Dictionary<string,string>>();var began=when(r["inicio_utc"]);var d=KnownAt(l,began);
    add(new ShadowStudy{Id=r["id"],Profile=r["perfil"],Address=r["ca"],Pair=r["par"],Dex=r["dex"],Symbol=r["token"],Source="DEX Screener (publico)",Reason=r["motivo"],Config=r["config"],Experiment=r["experimento"],Started=began,LastQuote=began,Entry=num(r["preco_inicial"]).Value,EntryLiq=num(r["liquidez_inicial"]),Amount=num(r["valor_hipotetico"]).Value,Gas=num(r["gas"]).Value,Fee=num(r["fee"]).Value,Slip=num(r["slippage"]).Value,TP=num(r["tp"]).Value,SL=num(r["sl"]).Value,BuyTax=num(r["buy_tax"]),SellTax=num(r["sell_tax"]),Qty=num(r["qtd_estimada"])},d,false);
   }
   var full=new HashSet<string>(LogRows(dir,"shadow_trades").Select(key),StringComparer.OrdinalIgnoreCase);int inside=0,foreign=0;
   foreach(var item in decisions){
    var d=item.Value.FirstOrDefault(r=>{string m=PlainReason(r["motivo_final"]);return r["modo"]=="Auto paper"&&r["tipo_pool"]=="Pool com liquidez"&&!m.Contains("Market cap acima")&&!m.Contains("idade maxima")&&m!="Ja operado neste livro"&&!m.StartsWith("Observando")&&!m.StartsWith("Ordem virtual")&&num(r["score"])>=20&&num(r["liquidez"])>0&&num(r["preco"])>0;});if(d==null)continue;inside++;if(full.Contains(item.Key))continue;
    // Amount, costs and limits come from a study with the same configuration, which holds them whatever its time.
    var model=studies.Select(s=>s.Key).FirstOrDefault(s=>s.Config==d["config"]);if(model==null){foreign++;continue;}
    var t=live(d);var a=ShadowStudy.Start(d["perfil"],t,PlainReason(d["motivo_final"]),d["config"],model.Amount,model.Gas,model.Fee,model.Slip,model.TP,model.SL,when(d["data_utc"]));if(!Rejections.Sellable(t))a.Qty=null;a.LastQuote=a.Started;add(a,d,true);
   }
   var quotes=new Dictionary<string,List<KeyValuePair<Token,bool>>>(StringComparer.OrdinalIgnoreCase);foreach(var s in studies)quotes[ObservationResearch.Key(s.Key.Address,s.Key.Pair,s.Key.Dex)]=new List<KeyValuePair<Token,bool>>();
   foreach(var r in LogRows(dir,"quotes")){List<KeyValuePair<Token,bool>> l;if(!quotes.TryGetValue(key(r),out l))continue;l.Add(new KeyValuePair<Token,bool>(new Token{Address=r["ca"],Pair=r["par"],Dex=r["dex"],Source=r["fonte"],Seen=when(r["cotacao_utc"]),Price=num(r["preco"]),MC=num(r["mc"]),Liquidity=num(r["liquidez"]),Volume=num(r["vol5m"]),Buys=num(r["buy5m"]),Sells=num(r["sell5m"]),Change=num(r["variacao5m"])},r["contexto"]!="Scanner"));}
   var missing=LogRows(dir,"shadow_gaps").GroupBy(r=>r["id"]).ToDictionary(g=>g.Key,g=>g.Select(r=>when(r["data_utc"])).ToArray());
   var records=new List<RejectionRecord>();int open=0;
   foreach(var s in studies){var a=s.Key;string k=ObservationResearch.Key(a.Address,a.Pair,a.Dex);var stop=a.Started.AddMinutes(126);
    var steps=quotes[k].Where(q=>(s.Value||q.Value)&&q.Key.Seen>=a.Started&&q.Key.Seen<=stop).Select(q=>new{At=q.Key.Seen,Quote=q.Key,Row=(Dictionary<string,string>)null}).Concat(decisions[k].Where(r=>when(r["data_utc"])>=a.Started&&when(r["data_utc"])<=stop).Select(r=>new{At=when(r["data_utc"]),Quote=(Token)null,Row=r})).ToList();
    DateTime[] gone;if(missing.TryGetValue(a.Id,out gone))steps.AddRange(gone.Select(g=>new{At=g,Quote=(Token)null,Row=(Dictionary<string,string>)null}));
    foreach(var x in steps.OrderBy(x=>x.At)){if(x.Row!=null)Rejections.Learn(a,live(x.Row),x.At);else if(x.Quote==null)Rejections.Absent(a,x.At);else{Rejections.Note(a,x.Quote,false,x.At);a.Apply(x.Quote,x.At);}}
    if(stop<=end)a.Apply(null,stop);if(!a.Complete){open++;continue;}records.Add(RejectionRecord.Of(a,stop));
   }
   using(var w=new StreamWriter(output,false,new System.Text.UTF8Encoding(true))){w.WriteLine(RejectionRecord.Header);foreach(var r in records)w.WriteLine(string.Join(",",r.Cells().Select(DiagnosticsLog.Cell)));}
   Console.WriteLine("contratos dentro da amostra: "+inside+" | estudos e acompanhamentos: "+studies.Count+" | ja operados, fora: "+held+" | sem duas horas de registro: "+open+" | estado na rejeicao desconhecido: "+unknown+" | configuracao sem estudo, fora: "+foreign);
   Action<string,IEnumerable<RejectionRecord>> show=(title,list)=>{var s=RejectionSummary.Of(list,0,0);Console.WriteLine("== "+title+": "+s.Pools.Length+" pools de "+s.Contracts+" contratos, "+s.Repeated+" repeticoes");foreach(var kind in RejectionSummary.Order.Where(z=>s.Count(z)>0))Console.WriteLine("  "+Rejections.Name(kind)+": "+s.Count(kind)+" (parciais "+s.Pools.Count(r=>r.Value==kind&&r.Partial)+")");if(title=="todos")foreach(var f in FilterRow.Of(s.Pools))Console.WriteLine("  filtro "+f.Name+": "+f.Pools+" pools, "+f.Lost+" perdidas de "+f.Settled+" com desfecho, "+f.Executable+" executaveis, alta mediana "+Fmt.Change(f.Peak)+" em "+Fmt.Age(f.PeakMin)+", estrategia fixa "+Fmt.Change(f.Result)+" ["+Fmt.Change(f.Mean.Low)+" a "+Fmt.Change(f.Mean.High)+"] n="+f.Measured+" ("+f.Wins+" ganhos), sem imposto "+Fmt.Change(f.Free.Value)+" ["+Fmt.Change(f.Free.Low)+" a "+Fmt.Change(f.Free.High)+"] n="+f.Free.N+". "+f.Reading);};
   show("estudos completos",records.Where(r=>!r.Light));show("sem vaga, com as cotacoes dos registros",records.Where(r=>r.Light));show("todos",records);foreach(var g in records.GroupBy(r=>r.Gate).OrderByDescending(g=>g.Count()))show("motivo: "+g.Key,g);return 0;
  }
 }
}
