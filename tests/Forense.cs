using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Front F of round P1. Every address, name, code and value is invented.
 public partial class MainForm {
  static partial void ForensicTests(Dictionary<string,Action> to,FakeNet net){
   to["p1 forense familia de codigo"]=ForensicFamily;to["p1 forense leitor de codigo"]=ForensicReader;to["p1 forense casos"]=ForensicCases;to["p1 forense disco"]=ForensicDisk;to["p1 forense sinais"]=ForensicSignalsTest;to["p1 forense origem"]=ForensicOrigin;
   to["p1 forense participantes"]=ForensicPeople;to["p1 forense sem futuro"]=ForensicNoFuture;to["p1 forense medidor"]=ForensicMeterTest;to["p1 forense janela"]=()=>ForensicWindow(net);to["p1 forense recursos"]=ForensicResources;
  }
  static readonly DateTime F0=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);
  static AssetKey Pool(int n){return new AssetKey("0x1"+n.ToString("x").PadLeft(39,'0'),"0x2"+n.ToString("x").PadLeft(39,'0'),Dex);}
  static PoolSight See(int n,double minute,double liquidity=20000,double price=1,double? buys=10,double? sells=8,double? volume=2000,string name=null,double? age=2,string creator=null){return new PoolSight{Asset=Pool(n),Symbol=name??"T"+n,Creator=creator,At=F0.AddMinutes(minute),Price=price,Liquidity=liquidity,Cap=price*1e5,Volume=volume,Buys=buys,Sells=sells,Age=age,Empty=liquidity==0};}
  // A case with a known end, in a few lines. life = minutes with liquidity; null = it stayed.
  static ForensicCase Past(CaseBook b,int n,double start,double? life,Action<PoolSight> also=null,Action<ForensicCase> known=null){
   Action<double,double> at=(m,l)=>{var q=See(n,m,l);if(also!=null){double keep=q.Liquidity.Value;also(q);if(m!=start)q.Liquidity=keep==0?0:q.Liquidity;}b.See(q);};at(start,20000);var c=b.Find(Pool(n).ToString());if(known!=null)known(c);
   if(life.HasValue){at(start+life.Value-.01,20000);at(start+life.Value,0);at(start+life.Value+.1,0);}else{at(start+100,20000);b.Tick(F0.AddMinutes(start+121));}Check(c.Decided,"caso encerrado: "+n+" "+c.Why);return c;
  }
  static Dictionary<string,StudyReading> Judged(CaseBook b,ForensicCase c,PoolSight q,out ForensicView v,Func<string,StudyReading> board=null){
   v=ForensicSignals.Judge(c,q,b,q.At,board);foreach(var r in v.Readings){string flaw=StudyReading.Flaw(r);Check(flaw==null,"leitura valida: "+r.Key+" "+flaw);Check(r.Has?r.State==ReadingState.Estimated&&!string.IsNullOrEmpty(r.Limits):!r.Value.HasValue&&!string.IsNullOrEmpty(r.Why),"estimativa com limite, ou ausencia com motivo: "+r.Key);}
   Check(v.Readings.Select(r=>r.Key).Distinct().Count()==v.Readings.Count,"cada leitura uma vez");return v.Readings.ToDictionary(r=>r.Key);
  }

  // Keccak-256 as Ethereum uses it, to check the table of functions against the text of each signature.
  static string Keccak4(string text){
   var s=new ulong[25];var block=new byte[136];var data=Encoding.ASCII.GetBytes(text);Array.Copy(data,block,data.Length);block[data.Length]=1;block[135]|=0x80;for(int i=0;i<17;i++)s[i]=BitConverter.ToUInt64(block,8*i);Func<ulong,int,ulong> rot=(x,n)=>n==0?x:x<<n|x>>64-n;int lfsr=1;
   for(int round=0;round<24;round++){
    var c=new ulong[5];for(int x=0;x<5;x++)c[x]=s[x]^s[x+5]^s[x+10]^s[x+15]^s[x+20];for(int x=0;x<5;x++){ulong d=c[(x+4)%5]^rot(c[(x+1)%5],1);for(int y=0;y<25;y+=5)s[x+y]^=d;}
    int px=1,py=0;ulong now=s[1];for(int t=0;t<24;t++){int nx=py,ny=(2*px+3*py)%5;px=nx;py=ny;ulong old=s[px+5*py];s[px+5*py]=rot(now,(t+1)*(t+2)/2%64);now=old;}
    for(int y=0;y<25;y+=5){var row=new[]{s[y],s[y+1],s[y+2],s[y+3],s[y+4]};for(int x=0;x<5;x++)s[x+y]=row[x]^~row[(x+1)%5]&row[(x+2)%5];}
    for(int j=0;j<7;j++){if((lfsr&1)!=0)s[0]^=1UL<<(1<<j)-1;lfsr=lfsr<<1^(lfsr>>7)*0x171;}
   }return string.Concat(BitConverter.GetBytes(s[0]).Take(4).Select(b=>b.ToString("x2")));
  }
  // A small contract: a table of functions, one address and one value fixed at the creation, and the signature of the compiler.
  static string CodeOf(string[] functions,string owner,string limit,string meta,string body="6001600201"){return "0x6080604052"+string.Concat(functions.Select(f=>"8063"+f+"14610100575b"))+"73"+owner+"7f"+limit+body+"00fe"+(meta==null?"":"a2646970667358221220"+meta+"64736f6c63430008140033");}

  static void ForensicFamily(){
   Check(Keccak4("transfer(address,uint256)")=="a9059cbb"&&Keccak4("balanceOf(address)")=="70a08231","keccak confere com funcoes conhecidas");foreach(var x in CodeFamily.Known)Check(Keccak4(x.Value)==x.Key,"assinatura: "+x.Value);
   var eight=new[]{"a9059cbb","70a08231","18160ddd","dd62ed3e","095ea7b3","23b872dd","40c10f19","8456cb59"};string a=new string('a',40),b=new string('b',40),one=new string('1',64),two=new string('2',64),m=new string('c',64),n=new string('d',64);
   var x1=CodeFamily.Of(CodeOf(eight,a,one,m));Check(x1!=null&&x1.Hash.Length==24&&x1.Selectors.Length==8&&x1.Powers.SequenceEqual(new[]{"mint(address,uint256)","pause()"}),"funcoes e poderes");
   Check(CodeFamily.Of(CodeOf(eight,b,two,n)).Hash==x1.Hash,"outro dono, outro limite e outra assinatura: a mesma familia");Check(CodeFamily.Of(CodeOf(eight,a,one,null)).Hash==x1.Hash,"sem a assinatura do compilador");Check(CodeFamily.Of(CodeOf(eight,a,one,m).ToUpperInvariant().Replace("0X","0x")).Hash==x1.Hash,"maiusculas nao mudam");
   var x2=CodeFamily.Of(CodeOf(eight,a,one,m,"6001600301"));Check(x2.Hash!=x1.Hash&&x2.Functions==x1.Functions,"outro codigo com as mesmas funcoes: outra familia, mesma tabela");var few=CodeFamily.Of(CodeOf(eight.Take(3).ToArray(),a,one,m));Check(few.Hash!=x1.Hash&&few.Functions==null,"poucas funcoes nao juntam contratos");
   string head="0x363d3d373d3d3d363d73",tail="5af43d82803e903d91602b57fd5bf3";var c1=CodeFamily.Of(head+a+tail);Check(c1.Clone&&c1.Target=="0x"+a&&c1.Hash==CodeFamily.Of(head+a+tail).Hash&&c1.Hash!=CodeFamily.Of(head+b+tail).Hash,"clone: a familia e o contrato que ele executa");
   Check(CodeFamily.Of("0x6000f4").Delegates&&!CodeFamily.Of("0x60f400").Delegates&&CodeFamily.Of("0x6000ff").Destroys,"instrucao nao se confunde com dado");
   foreach(var bad in new object[]{null,"0x","","0x123","0xzz","abc",5,"0xef0100"+a})Check(CodeFamily.Of(bad)==null,"nao e codigo de contrato: "+bad);foreach(var odd in new[]{"0x7f","0x73aabb","0x63","0x6080a264","0xffff","0x60"+new string('0',40)+"0033"})Check(CodeFamily.Of(odd)!=null,"codigo cortado nao derruba: "+odd);
   var r=new Random(7);for(int i=0;i<400;i++){var bytes=new byte[1+r.Next(300)];r.NextBytes(bytes);string hex="0x"+string.Concat(bytes.Select(v=>v.ToString("x2")));var f=CodeFamily.Of(hex);if(f!=null)foreach(var i2 in CodeFamily.Readings(f,new ChainAnswer{Block=5})){string flaw=StudyReading.Flaw(i2);Check(flaw==null,"leitura valida: "+i2.Key+" "+flaw);}}
   Check(CodeFamily.Readings(x1,new ChainAnswer{Block=5}).Single(i=>i.Key=="familia_codigo").Text==x1.Hash&&CodeFamily.Readings(c1,new ChainAnswer{Block=5}).Count(i=>i.Has)==1,"o nome combinado com a frente G, e um clone so diz a familia");
  }
  static void ForensicReader(){
   var chain=new FakeChain();var codes=new Dictionary<string,string>();chain.Answer=(q,block)=>{string c;return codes.TryGetValue((string)q.Args[0],out c)?c:"0x";};var told=new List<StudyReading>();Action<AssetKey,List<StudyReading>> tell=(a,rows)=>told.AddRange(rows);
   try{
    SpareChain.Now=chain;for(int i=1;i<=20;i++)codes[Pool(i).Address]="0x600"+i%3+"00";var r=new FamilyReader();for(int i=1;i<=20;i++)r.Want(Pool(i),i);r.Want(Pool(3),50);Check(r.Waiting==20,"o mesmo contrato entra uma vez");
    var first=r.Next(50,tell);Check(first.Count==FamilyReader.Batch&&chain.Requests==1&&first.Any(x=>x.Key.Equals(Pool(20))),"oito por vez, em um pedido, os mais novos primeiro");Check(!r.Due(60)&&r.Due(81),"espera entre os pedidos");
    r.Next(81,tell);r.Next(112,tell);Check(r.Waiting==0&&r.Read==20&&told.Where(i=>i.Key=="familia_codigo").Select(i=>i.Text).Distinct().Count()==3,"tres familias em vinte contratos");
    // "0x" may be a late node: asked again, and at the end unknown with a reason, never "no code".
    told.Clear();r=new FamilyReader();r.Want(Pool(99),0);double t=0;for(int i=0;i<30&&r.Waiting>0;i++){t+=600;if(r.Due(t))r.Next(t,tell);}Check(r.Failed==1&&r.Asked==FamilyReader.Tries&&told.Single().State==ReadingState.Failed&&!told[0].Has,"sem codigo depois de quatro tentativas: falha com motivo");
    told.Clear();r=new FamilyReader();r.Want(Pool(1),0);chain.Off="desligado";for(int i=1;i<20;i++)r.Next(i*31,tell);Check(r.Waiting==1&&r.Asked==0&&told.Count==0&&r.Gap=="desligado","sem acesso, nada e contado como tentativa");chain.Off=null;
    chain.Fail=AskIssue.Transient;chain.FailTimes=1;r.Next(700,tell);Check(r.Waiting==1&&told.Count==0,"falha passageira espera");r.Next(900,tell);Check(r.Waiting==0&&r.Read==1,"e depois le");
    r=new FamilyReader();int asked=chain.Requests;for(int i=0;i<300;i++)r.Want(Pool(1000+i),0);for(int i=0;i<60;i++)r.Next(i*30,tell);Check(r.Asked<=FamilyReader.PerHour,"limite por hora: "+r.Asked);r=new FamilyReader();for(int i=0;i<FamilyReader.MostWaiting+50;i++)r.Want(Pool(5000+i),i);Check(r.Waiting==FamilyReader.MostWaiting&&r.Lost==50,"fila com limite, e o que saiu e contado");
    var hostile=new HostileChain();SpareChain.Now=hostile;r=new FamilyReader();for(int i=0;i<40;i++)r.Want(Pool(i+1),0);told.Clear();for(int i=1;i<200;i++)r.Next(i*30,tell);Check(told.All(i=>StudyReading.Flaw(i)==null),"cadeia que mente e cai nao gera leitura malformada");
   }finally{P0Clean();}
  }

  static void ForensicCases(){
   var b=new CaseBook(null);Check(b.See(See(1,0,4999))==null&&b.Open.Count==0,"menos de cinco mil nao abre caso");var c=b.See(See(1,1));Check(c!=null&&c.Liquidity==20000&&c.Age==2,"abre na primeira leitura avaliavel");Check(b.See(See(1,1))==null&&b.See(See(1,.5))==null,"a mesma leitura, ou uma mais velha, nao conta");
   Check(b.See(See(1,2,9000))==null&&!c.Fell.HasValue,"perda de metade nao e o fim, e nao se avalia um pool ja quebrado");Check(b.See(See(1,3))==c,"voltou");Check(b.See(See(1,4,1500))==null&&c.Fell.HasValue&&!c.Closed,"a primeira leitura sem liquidez espera a segunda");Check(b.See(See(1,5))==c&&!c.Fell.HasValue,"e a leitura seguinte desmente a primeira");
   b.See(See(1,6,0));b.See(See(1,6,0));Check(!c.Closed,"a mesma leitura duas vezes nao sao duas");b.See(See(1,7,0));Check(c.End==CaseEnd.Emptied&&c.Fell==F0.AddMinutes(6)&&c.Ended==F0.AddMinutes(7)&&c.Life==5&&c.Healthy==F0.AddMinutes(5),"duas leituras encerram, com a hora da primeira queda e a hora em que se soube");Check(b.See(See(1,8))==null&&b.Open.Count==0,"um pool, um caso");
   b.See(See(2,10));b.See(See(2,20,0));b.Tick(F0.AddMinutes(131));Check(b.Find(Pool(2).ToString()).End==CaseEnd.Unknown,"queda sem segunda leitura: desconhecido");
   b.See(See(3,10));b.See(See(3,90));b.Tick(F0.AddMinutes(129));Check(!b.Find(Pool(3).ToString()).Closed,"antes de duas horas, aberto");b.Tick(F0.AddMinutes(130));Check(b.Find(Pool(3).ToString()).End==CaseEnd.Unknown,"visto so ate 80 min: desconhecido, nunca \"ficou\"");
   b.See(See(4,10));b.See(See(4,107));b.Tick(F0.AddMinutes(130));Check(b.Find(Pool(4).ToString()).End==CaseEnd.Stayed,"visto perto do fim");
   b.See(See(5,200));b.Tick(F0.AddMinutes(150));var back=b.Find(Pool(5).ToString());Check(back.End==CaseEnd.Unknown&&back.Why.Contains("relógio"),"relogio que volta encerra sem conclusao");
   b.See(See(6,210));b.Prove(Pool(6).ToString(),F0.AddMinutes(212));var p=b.Find(Pool(6).ToString());Check(p.End==CaseEnd.Emptied&&p.Proven==F0.AddMinutes(212),"dois operadores encerram o caso");b.See(See(7,210));b.See(See(7,211,0));b.See(See(7,212,0));b.Prove(Pool(7).ToString(),F0.AddMinutes(215));Check(b.Find(Pool(7).ToString()).Proven.HasValue,"a prova pode chegar depois");b.Prove(Pool(4).ToString(),F0.AddMinutes(900));Check(!b.Find(Pool(4).ToString()).Proven.HasValue,"o que caiu depois das duas horas nao muda o caso");
   var full=new CaseBook(null);for(int i=0;i<CaseBook.MostOpen+5;i++)full.See(See(10000+i,1));Check(full.Open.Count==CaseBook.MostOpen&&full.Lost==5,"limite de casos abertos, com a perda contada");
  }
  static void ForensicDisk(){
   string dir=NewFolder();var b=new CaseBook(dir);var c=Past(b,1,0,5,q=>{q.Symbol="Aspas \"e\" ção 🚀";q.Creator=WalletWorld.A(3);},x=>{x.Family="abc";x.Buyers=new[]{WalletWorld.A(1),WalletWorld.A(2)};});c.Judged["idade"]=F0.AddTicks(1234567);c.Fired["idade"]=F0.AddTicks(1234567);b.See(See(2,3));b.See(See(2,4,buys:30,sells:0));Check(b.Write(b.Take()),"gravado");Check(b.Take().Lines.Length==0,"nada fica para gravar duas vezes");
   var o=new CaseBook(dir);o.Load(F0.AddMinutes(10));var r=o.Find(c.Id);Check(o.Damaged==0&&CaseBook.Line(r)==CaseBook.Line(c)&&r.Fired["idade"]==F0.AddTicks(1234567)&&r.Fell==c.Fell&&r.Buyers.Length==2,"o caso volta igual, com as horas inteiras");var open=o.Find(Pool(2).ToString());Check(!open.Closed&&open.Resumed,"o aberto continua, marcado como interrompido");
   var q2=See(2,5,buys:30,sells:0);o.See(q2);ForensicView v;var said=Judged(o,open,q2,out v);Check(!said["vendas_ausentes_min"].Has&&!v.Alarms.ContainsKey("sem_venda"),"com o programa fechado no meio, nao se afirma que nao houve venda");o.See(See(2,6,0));o.See(See(2,7,0));o.Write(o.Take());
   File.AppendAllText(Path.Combine(dir,CaseBook.FileName),"{\"v\":1,\"rede\":\"bsc\",\"ca\":\"0x1");var t=new CaseBook(dir);t.Load(F0.AddMinutes(10));Check(t.Damaged==1&&t.Ended.Length==2&&t.Open.Count==0,"linha cortada e ignorada, e o fim vale mais que o arquivo de abertos");Past(t,3,20,5);t.Write(t.Take());t=new CaseBook(dir);t.Load(F0.AddMinutes(30));Check(t.Damaged==0&&t.Ended.Length==3,"o arquivo foi refeito e segue inteiro");
   var late=new CaseBook(dir);late.Load(F0.AddDays(CaseBook.KeepDays+1));Check(late.Ended.Length==0,"casos muito antigos saem");
   string blocked=NewFolder();Directory.CreateDirectory(Path.Combine(blocked,CaseBook.OpenName));var x1=new CaseBook(blocked);Past(x1,1,0,5);var d=x1.Take();Check(!x1.Write(d)&&x1.Fault=="disco","falha do disco e dita");x1.Return(d);Directory.Delete(Path.Combine(blocked,CaseBook.OpenName));Check(x1.Write(x1.Take()),"e a gravacao continua depois");var x2=new CaseBook(blocked);x2.Load(F0.AddMinutes(9));Check(x2.Ended.Length==1&&x2.Damaged==0,"sem perder o caso");
   Directory.Delete(dir,true);Directory.Delete(blocked,true);
  }

  static void ForensicSignalsTest(){
   var b=new CaseBook(null);ForensicView v;var q=See(500,1000);var c=b.See(q);var said=Judged(b,c,q,out v);Check(new[]{"molde_colapsos_n","homonimos_colapsos_n","semelhanca_colapso_pct","risco_tempo_15m_pct","risco_tempo_60m_pct","criador_colapso_pct","familia_colapso_pct","financiador_colapso_pct","carteiras_comuns_n","volume_lado_unico_pct","volume_ticket_variacao_x","volume_indicios_n"}.All(k=>!said[k].Has),"sem casos anteriores, nada e afirmado");Check(v.Alarms.Count(x=>x.Value)==1&&v.Alarms["idade"],"so a idade avisa");
   b=new CaseBook(null);for(int i=0;i<40;i++)Past(b,i,i*3,i<30?(double?)20:null,i<30?(Action<PoolSight>)null:x=>{if(x.Liquidity>0){x.Liquidity=90000;x.Cap=9e6;}});for(int i=0;i<3;i++)Past(b,60+i,200,10,x=>x.Symbol=" Repetido ");
   q=See(501,1000,name:"repetido");c=b.See(q);said=Judged(b,c,q,out v);Check(said["molde_colapsos_n"].Value==33&&v.Alarms["molde"],"mesma liquidez inicial: "+said["molde_colapsos_n"].Value);Check(said["homonimos_colapsos_n"].Value==3&&v.Alarms["homonimos"],"mesmo nome");Check(said["semelhanca_colapso_pct"].Value==100&&said["semelhanca_colapso_pct"].Limits.Contains("25"),"os vizinhos cairam");
   Check(Math.Abs(said["risco_tempo_15m_pct"].Value.Value-100*3/43.0)<.01&&Math.Abs(said["risco_tempo_60m_pct"].Value.Value-100*33/43.0)<.01&&!v.Alarms["risco_tempo"],"tres cairam em 10 min e trinta em 20: "+said["risco_tempo_15m_pct"].Value+" "+said["risco_tempo_60m_pct"].Value);
   var later=See(501,1012,name:"repetido");b.See(later);said=Judged(b,c,later,out v);Check(said["risco_tempo_15m_pct"].Value==75,"quem ja tinha caido neste ponto sai da conta: "+said["risco_tempo_15m_pct"].Value);later=See(501,1070,name:"repetido");b.See(later);said=Judged(b,c,later,out v);Check(!said["risco_tempo_60m_pct"].Has,"alem das duas horas nao ha resposta");
   var far=See(502,1000,3e6,1,900,900,9e6,age:4000);c=b.See(far);said=Judged(b,c,far,out v);Check(!said["semelhanca_colapso_pct"].Has&&!v.Alarms.ContainsKey("semelhanca")&&said["molde_colapsos_n"].Value==0&&!said["risco_tempo_15m_pct"].Has,"sem casos parecidos, abstencao");
   // Volume and sales.
   b=new CaseBook(null);for(int i=0;i<6;i++){q=See(1,i,buys:30,sells:0,volume:3000+i);c=b.See(q);}said=Judged(b,c,q,out v);Check(v.Alarms["sem_venda"]&&v.Alarms["lado_unico"]&&said["vendas_ausentes_min"].Value==5&&said["volume_lado_unico_pct"].Value==100,"vinte compras e nenhuma venda");q=See(1,6,buys:30,sells:1);b.See(q);Judged(b,c,q,out v);Check(!v.Alarms["sem_venda"],"uma venda acaba com o aviso");
   b=new CaseBook(null);for(int i=0;i<6;i++){q=See(2,i,buys:100,sells:100,volume:90000+i);c=b.See(q);}said=Judged(b,c,q,out v);Check(said["volume_indicios_n"].Value==3&&v.Alarms["volume"],"tres indicios de volume artificial");b=new CaseBook(null);var r=new Random(3);for(int i=0;i<6;i++){q=See(2,i,buys:60+r.Next(60),sells:20+r.Next(30),volume:3000+r.Next(6000),price:1+i*.2);c=b.See(q);}said=Judged(b,c,q,out v);Check(said["volume_indicios_n"].Value==0&&!v.Alarms["volume"],"negocio comum nao tem indicio");
   b=new CaseBook(null);q=See(3,0,buys:null,sells:null,volume:null);c=b.See(q);said=Judged(b,c,q,out v);Check(!said["volume_giro_x"].Has&&!said["vendas_ausentes_min"].Has&&!said["volume_indicios_n"].Has&&!v.Alarms.ContainsKey("sem_venda"),"fonte sem negocios: desconhecido, e nao zero");
   // A trade moves price and liquidity together; a withdrawal moves only the liquidity.
   b=new CaseBook(null);b.See(See(4,0));q=See(4,1,20000/Math.Sqrt(2),.5);c=b.See(q);said=Judged(b,c,q,out v);Check(Math.Abs(said["liquidez_raiz_x"].Value.Value-1)<1e-9&&!v.Alarms["liquidez"]&&said["liquidez_saltos_n"].Value==0,"queda do preco nao e retirada");q=See(4,2,20000*Math.Sqrt(.9)*.7,.9);b.See(q);said=Judged(b,c,q,out v);Check(v.Alarms["liquidez"]&&said["liquidez_saltos_n"].Value==1,"retirada de 30%");
  }
  static void ForensicOrigin(){
   ForensicView v;var b=new CaseBook(null);string bad=WalletWorld.A(7),good=WalletWorld.A(8);for(int i=0;i<30;i++)Past(b,i,i,i%2==0?(double?)8:null,null,x=>x.Family="plataforma");for(int i=0;i<4;i++)Past(b,40+i,200+60*i,6,x=>x.Creator=bad,x=>{x.Family="golpe";x.Funder=WalletWorld.A(70);x.Buyers=Enumerable.Range(100,8).Select(WalletWorld.A).ToArray();});for(int i=0;i<4;i++)Past(b,50+i,200,null,x=>x.Creator=good);
   Func<int,Action<ForensicCase>,Dictionary<string,StudyReading>> judge=(n,set)=>{var q=See(n,1000);var c=b.See(q);set(c);return Judged(b,c,q,out v);};v=null;
   var r=judge(100,c=>{c.Creator=bad;c.Family="golpe";c.Funder=WalletWorld.A(70);c.Buyers=new[]{WalletWorld.A(101),WalletWorld.A(102),WalletWorld.A(103),WalletWorld.A(999)};});Check(v.Alarms["criador"]&&v.Alarms["familia"]&&v.Alarms["financiador"]&&v.Alarms["carteiras"],"a mesma origem de quatro colapsos");Check(r["criador_vistos_n"].Value==4&&Math.Abs(r["criador_vida_min"].Value.Value-6)<.01&&r["criador_intervalo_min"].Value==60,"vida e intervalo dos anteriores");Check(r["criador_colapso_pct"].Value>50&&r["criador_colapso_pct"].Value<100,"poucos casos nao viram certeza: "+r["criador_colapso_pct"].Value);Check(r["carteiras_comuns_colapsos_n"].Value==4,"tres compradores em comum");
   r=judge(101,c=>{c.Creator=good;c.Family="plataforma";c.Buyers=new[]{WalletWorld.A(101),WalletWorld.A(102)};});Check(!v.Alarms["criador"]&&r["criador_colapso_pct"].Value<50,"criador sem colapsos");Check(!r["familia_colapso_pct"].Has&&r["familia_vistos_n"].Value==30&&!v.Alarms.ContainsKey("familia"),"familia grande e plataforma, e nao acusa");Check(!r["carteiras_comuns_n"].Has&&!v.Alarms.ContainsKey("carteiras"),"dois compradores nao bastam");
   judge(102,c=>{c.Buyers=new[]{WalletWorld.A(101),WalletWorld.A(102),WalletWorld.A(300)};});Check(!v.Alarms["carteiras"],"dois em comum nao ligam dois tokens");
   // Readings of the chain only count when they were already known, and with a value.
   var at=F0.AddMinutes(1000);var board=new Dictionary<string,StudyReading>{{"lp_livre_pct",new StudyReading{Key="lp_livre_pct",Value=80,State=ReadingState.Proven,KnownAt=at.AddMinutes(-1)}},{"bundle_pct",new StudyReading{Key="bundle_pct",Value=80,State=ReadingState.Estimated,KnownAt=at.AddSeconds(1)}},{"participantes_maior_pct",StudyReading.Missing("participantes_maior_pct","sem leitura")}};
   var q1=See(103,1000);var c1=b.See(q1);Judged(b,c1,q1,out v,k=>{StudyReading i;return board.TryGetValue(k,out i)?i:null;});Check(v.Alarms["lp_livre"]&&!v.Alarms.ContainsKey("bundle")&&!v.Alarms.ContainsKey("concentrado"),"o que ainda nao era conhecido, ou nao tem valor, nao avisa");
  }
  static void ForensicPeople(){
   ChainPlaces.Register();var w=new WalletWorld().Launch();for(int i=1;i<=10;i++)w.Buy(WalletWorld.Birth+20+i*5,Wa(i),1000000);for(int i=1;i<=3;i++)w.Sell(WalletWorld.Birth+200+i,Wa(i),1000000);var d=Read(w);var r=Participants.Of(d.Report,d.Facts.To,null);Check(r.Count==3&&r.All(i=>StudyReading.Flaw(i)==null),"leituras validas");Func<string,double> of=k=>r.Single(i=>i.Key==k).Value.Value;
   Check(Math.Abs(of("volume_mesmas_carteiras_pct")-100*6/13.0)<.01,"ida e volta: "+of("volume_mesmas_carteiras_pct"));Check(Math.Abs(of("participantes_maior_pct")-100*2/13.0)<.01&&Math.Abs(of("participantes_efetivos_n")-169/19.0)<.01,"concentracao do volume: "+of("participantes_efetivos_n"));Check(Participants.First(d.Report).Length==10,"primeiros compradores");
   d.Report.Groups.Add(new ChainGroup{Members=Enumerable.Range(1,5).Select(Wa).ToList()});r=Participants.Of(d.Report,d.Facts.To,null);Check(Math.Abs(of("participantes_maior_pct")-100*8/13.0)<.01,"um grupo conta como um");d.Facts.Nonces[Wa(1)]=ChainAnalysis.ServiceNonce+1;Check(!Participants.First(d.Report).Contains(Wa(1)),"endereco de servico nao liga tokens");
   d.Report.Missing="nao lido";Check(Participants.Of(d.Report,1,null).All(i=>!i.Has)&&Participants.Of(null,null,null).All(i=>!i.Has&&i.Why!="")&&Participants.First(null).Length==0,"sem leitura, desconhecido");
  }

  // The same stream, cut at any moment, gives the same warnings up to that moment. What comes later changes nothing before it.
  static void ForensicNoFuture(){
   var r=new Random(11);var all=new List<PoolSight>();for(int n=0;n<90;n++){double start=r.Next(400),end=start+(r.Next(4)==0?130:2+r.Next(60)),liq=8000+1000*r.Next(6);double mark=1;for(double m=start;m<start+125;m+=.7+r.NextDouble()){mark*=1+(r.NextDouble()-.5)*.1;all.Add(m>end?See(n,m,0):See(n,m,liq*Math.Sqrt(mark),mark,r.Next(60),r.Next(3)==0?0:r.Next(40),r.Next(20000),"N"+n%25,creator:WalletWorld.A(n%30)));}}
   all=all.OrderBy(q=>q.At).ToList();Func<DateTime,List<string>> run=until=>{
    var lines=new List<string>();var study=new ForensicStudy(null){Tell=(a,i)=>{},Ask=(a,k)=>null,Proofs=()=>new List<KeyValuePair<AssetKey,StudyReading>>()};DateTime now=F0;study.Tell=(a,i)=>lines.Add(History.Text(now)+a+i.Key+(i.Value.HasValue?i.Value.Value.ToString("R",CultureInfo.InvariantCulture):i.Text??i.Why));foreach(var q in all.Where(x=>x.At<until)){now=q.At;study.Replay(new[]{q},now);}Check(study.Book.Ended.Length>5,"ha casos encerrados");return lines;};
   var whole=run(DateTime.MaxValue);foreach(int m in new[]{150,300,420}){var until=F0.AddMinutes(m);string text=History.Text(until);var part=run(until);Check(part.Count>200&&part.SequenceEqual(whole.Where(l=>string.CompareOrdinal(l.Substring(0,text.Length),text)<0)),"cortar em "+m+" min nao muda o que veio antes");}
   var b=new CaseBook(null);for(int i=0;i<40;i++)Past(b,i,0,5);var c=b.See(See(99,5));Check(b.Past(c,F0.AddMinutes(5.1)).Length==0&&b.Past(c,F0.AddMinutes(5.2)).Length==40,"o fim so vale depois de conhecido: a segunda leitura, e nao a hora da queda");
  }

  static void ForensicMeterTest(){
   var b=new CaseBook(null);for(int i=0;i<10;i++){var c=Past(b,i,i*200,i<6?(double?)30:null,x=>x.Liquidity=x.Liquidity==0?0:10000*Math.Pow(1.5,i));c.Judged["molde"]=c.Opened;if(i<4||i==9)c.Fired["molde"]=c.Opened.AddMinutes(i==3?29.9:10);}
   var gone=Past(b,20,3000,null);gone.End=CaseEnd.Unknown;gone.Judged["molde"]=gone.Fired["molde"]=gone.Opened;var s=SignalMeter.Score(b.Ended).Single(x=>x.Signal.Key=="molde");
   Check(s.Cases==11&&s.Judged==11&&s.Unknown==1&&s.True==4&&s.False==1&&s.Missed==2&&s.Quiet==3,"tabela de quatro lados, sem os desconhecidos");Check(Math.Abs(s.Precision.Value-80)<1e-9&&Math.Abs(s.FalseWarnings.Value-20)<1e-9&&Math.Abs(s.FalseRate.Value-25)<1e-9&&Math.Abs(s.Recall.Value-400/6.0)<1e-9&&Math.Abs(s.Base.Value-60)<1e-9,"as duas contas de aviso falso sao diferentes");
   Check(Math.Abs(s.UsefulRecall.Value-50)<1e-9&&Math.Abs(s.Lead.Value-1199.4)<.1,"antecedencia ate a ultima leitura com liquidez: "+s.Lead);Check(!s.Enough&&s.Groups==5&&s.CalmGroups==4,"amostra insuficiente: "+s.Groups+" "+s.CalmGroups);Check(s.Low<80&&s.High>80,"intervalo");
   var none=SignalMeter.Score(b.Ended).Single(x=>x.Signal.Key=="criador");Check(none.Judged==0&&!none.Precision.HasValue&&!none.Recall.HasValue&&SignalMeter.Text(b.Ended).Contains("não medido"),"sem dados: nao medido, e nunca zero");Check(!SignalMeter.Score(b.Ended,true).Single(x=>x.Signal.Key=="molde").Precision.HasValue,"sem colapso comprovado nao ha precisao");
   b.Prove(Pool(0).ToString(),F0.AddMinutes(31));s=SignalMeter.Score(b.Ended,true).Single(x=>x.Signal.Key=="molde");Check(s.True==1&&s.Missed==0&&s.Unknown==6,"comprovado por dois operadores e contado a parte");Check(SignalMeter.Csv("x",b.Ended).All(l=>l.Split(',').Length==SignalMeter.Header.Split(',').Length)&&SignalMeter.Csv("x",b.Ended).Count()==2*ForensicSignals.All.Length,"planilha");
   var g=new CaseBook(null);for(int i=0;i<30;i++)Past(g,i,i*200,20,x=>{x.Symbol="Igual";});Check(SignalMeter.Groups(g.Ended).Values.Distinct().Count()==1,"trinta pools do mesmo nome sao um grupo");double lo,hi;SignalMeter.Wilson(1,30,out lo,out hi);Check(lo>.88&&lo<.89&&hi==1,"intervalo de Wilson");Check(SignalMeter.Text(new ForensicCase[0]).Contains("Casos encerrados: 0"),"sem casos");
  }

  static void ForensicWait(MainForm f){var w=Stopwatch.StartNew();while(f.forensic!=null&&f.forensic.Working&&w.ElapsedMilliseconds<8000){Thread.Sleep(5);Application.DoEvents();}}
  static void ForensicWindow(FakeNet net){
   string off=null;foreach(bool on in new[]{false,true})try{
    string dir=NewFolder();SpareWeb.Now=new HostileWeb();using(var f=OpenStudies(dir,on,new HostileChain(),on)){ // the web of the other fronts is simulated, so every hit counted below would be of the engine
     int hits;lock(net.Hits)hits=net.Hits.Values.Sum();string got=P0Session(f,120);ForensicWait(f);lock(net.Hits)Check(net.Hits.Values.Sum()==hits,"nenhum pedido novo as fontes do motor");
     if(!on){off=got;Check(f.forensic==null&&!Moments.Listeners.Any(x=>x.Study=="forense")&&!Directory.Exists(Path.Combine(dir,"estudos-cadeia","forense")),"desligado, nao ouve, nao calcula e nao cria pasta");Check(!f.ChainReports().Any(x=>x.Front=="P1-F"),"desligado, nao ha relatorio");}
     else{
      Check(got==off,"com todos os estudos ligados, a carteira e a mesma");Check(f.forensic!=null&&f.forensic.Judged>0&&f.forensic.Faults==0&&!Moments.Listeners.Any(x=>x.Study=="forense"&&x.Out),"estudou sem falhar: "+f.forensic.Judged+" "+f.forensic.Trouble);
      var a=AssetKey.Of(f.tokens.Values.First(t=>t.Symbol=="J0"));Check(ReadingBoard.At(a,DateTime.UtcNow).Any(i=>i.Rules==ForensicSignals.Rules&&i.KnownAt.Kind==DateTimeKind.Utc),"leituras no quadro");
      var gone=f.tokens.Values.First(t=>t.Symbol=="J1").Copy();foreach(double wait in new[]{0,.05}){var e=gone.Copy();e.Liquidity=0;f.DataFollowed(new Dictionary<string,Token>(),new HashSet<string>(),DateTime.UtcNow.AddSeconds(wait),new HashSet<string>(),new Dictionary<string,Token>{{"x",e}});}f.ChainStudiesTick(DateTime.UtcNow.AddSeconds(1));ForensicWait(f);var c=f.forensic.Book.Find(AssetKey.Of(gone).ToString());Check(c!=null&&(c.Closed||c.Fell.HasValue),"o pool esvaziado, que nao volta como cotacao, foi ouvido");
      string stage=NewFolder();f.ExportChainStudies(stage);var files=Directory.GetFiles(stage,"forense-*",SearchOption.AllDirectories);Check(files.Length==2&&files.All(x=>File.ReadAllText(x).IndexOf("0x",StringComparison.Ordinal)<0),"a exportacao leva so totais");Directory.Delete(stage,true);
     }f.closing=true;f.CloseChainStudies();if(on)Check(File.Exists(Path.Combine(dir,"estudos-cadeia","forense",CaseBook.OpenName)),"ao fechar, os casos ficam guardados");
    }
    if(on){Studies.Use(null);using(var f=OpenStudies(dir,true,null,true)){f.ChainStudiesTick(DateTime.UtcNow);ForensicWait(f);Check(f.forensic.Book.Open.Count>0&&f.forensic.Book.Open.All(c=>c.Resumed)&&f.forensic.Book.Damaged==0,"os casos continuam depois de reabrir");ForensicSwitch(f,StudiesP1.Forensic,false);f.ChainStudiesTick(DateTime.UtcNow);Check(!Moments.Listeners.Any(x=>x.Study=="forense"),"desligar para de ouvir na hora");foreach(var c in f.forensic.Book.Open)c.Resumed=false;ForensicSwitch(f,StudiesP1.Forensic,true);f.ChainStudiesTick(DateTime.UtcNow);ForensicWait(f);Check(f.forensic.Book.Open.Count>0&&f.forensic.Book.Open.All(c=>c.Resumed),"o tempo desligado e uma lacuna nos casos abertos");f.closing=true;}}
   }finally{P1Clean();}
  }
  static void ForensicSwitch(MainForm f,string key,bool on){f.Prefs.Studies[key]=on;Studies.Use(f.Prefs.Studies);}

  static void ForensicResources(){
   string dir=NewFolder();GC.Collect();long before=GC.GetTotalMemory(true);var b=new CaseBook(dir);var r=new Random(5);for(int i=0;i<CaseBook.MostClosed+100;i++)Past(b,i,i*.05,5+r.Next(60),x=>{if(x.Liquidity>0)x.Liquidity=6000+(double)(i*7919%90000);x.Creator=WalletWorld.A(i%2000);x.Symbol="N"+i%900;},c=>{c.Family="f"+i%500;c.Buyers=Enumerable.Range(i%700,Participants.Kept).Select(WalletWorld.A).ToArray();foreach(var s in ForensicSignals.All)c.Judged[s.Key]=c.Fired[s.Key]=c.Opened;});
   Check(b.Ended.Length<=CaseBook.MostClosed,"limite de casos");GC.Collect();double mb=(GC.GetTotalMemory(true)-before)/1048576.0;var w=Stopwatch.StartNew();b.Write(b.Take());double wrote=w.Elapsed.TotalMilliseconds,disk=b.Disk()/1048576.0;w.Restart();new CaseBook(dir).Load(F0.AddDays(1));double load=w.Elapsed.TotalMilliseconds;
   ForensicView v;var q=See(90001,2000);var now=b.See(q);now.Family="f1";now.Creator=WalletWorld.A(1);now.Buyers=Enumerable.Range(1,20).Select(WalletWorld.A).ToArray();Judged(b,now,q,out v);w.Restart();for(int i=0;i<50;i++)ForensicSignals.Judge(now,q,b,q.At,null);double each=w.Elapsed.TotalMilliseconds/50;w.Restart();SignalMeter.Text(b.Ended);double text=w.Elapsed.TotalMilliseconds;
   Console.WriteLine("  "+b.Ended.Length+" casos: "+mb.ToString("0.0")+" MB de memoria, "+disk.ToString("0.0")+" MB em disco, gravar "+wrote.ToString("0")+" ms, abrir "+load.ToString("0")+" ms, cada avaliacao "+each.ToString("0.0")+" ms, relatorio "+text.ToString("0")+" ms");Check(mb<80&&disk<40&&each<100&&load<30000,"dentro dos limites");Directory.Delete(dir,true);
  }
 }
}
