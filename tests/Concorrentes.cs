// Testes do estudo de concorrentes (tokens com o mesmo nome). Contratos, contas e precos daqui sao simulados.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,Action> Rivals524(FakeNet net){return new Dictionary<string,Action>{{"concorrentes memoria",RivalMemory},{"concorrentes grupos",RivalGrouping},{"concorrentes sem futuro",RivalAsOf},{"concorrentes caso",RivalFates},{"concorrentes resultados",RivalTable},{"concorrentes programa",()=>RivalProgram(net)},{"concorrentes volume",RivalLoad}};}
  static readonly DateTime R0=new DateTime(2026,2,3,10,0,0,DateTimeKind.Utc);
  static Token Rival(char id,string name,double minute,double? liquidity,double? mc=50000,double? born=0){return new Token{Address=Addr(id),Pair="0x"+new string(id,39)+"f",Dex=Dex,Source="DEX Screener (publico)",Symbol=name,Name=name,Price=mc/1e9,MC=mc,Liquidity=liquidity,Volume=900,Buys=9,Sells=4,Age=born.HasValue?(double?)minute-born:null,Seen=R0.AddMinutes(minute),FirstSeen=R0.AddMinutes(minute)};}
  static List<RivalTrack> Tracks(params Token[] quotes){var all=new Dictionary<string,RivalTrack>();foreach(var t in quotes){RivalTrack x;string k=ObservationResearch.Key(t);if(!all.TryGetValue(k,out x))all[k]=x=RivalTrack.Of(t);x.Read(t);}return all.Values.ToList();}
  static RivalRow Row(RivalGroup g,char id){return g.Rows.Single(r=>r.Track.Address==Addr(id));}

  static void RivalMemory(){
   var x=Tracks(Rival('a',"LUA",10,20000),Rival('a',"LUA",11,30000)).Single();Check(x.FirstLiquidity==20000&&x.PeakLiquidity==30000&&x.Created==R0&&!x.Collapsed,"primeira leitura, pico e idade");
   x.Read(Rival('a',"LUA",10.5,1));Check(x.Liquidity==30000&&x.LowAt==null,"leitura fora de ordem nao entra");var old=Rival('a',"LUA",12,1);old.Photo=Photo.Older;x.Read(old);old=Rival('a',"LUA",12,1);old.Photo=Photo.Unsure;x.Read(old);old=Rival('a',"LUA",12,1);old.FirstSeen=old.Seen.AddSeconds(-331);x.Read(old);Check(x.Liquidity==30000,"cotacao antiga, incerta ou congelada nao entra");
   x.Read(Rival('a',"LUA",12,null));Check(x.Liquidity==30000&&x.LowAt==null,"liquidez desconhecida nao e queda");x.Read(Rival('a',"LUA",13,.05));Check(!x.Collapsed&&x.LowAt.HasValue,"uma leitura nao basta");x.Read(Rival('a',"LUA",13.2,.05));Check(!x.Collapsed,"duas leituras em 12 s tambem nao");x.Read(Rival('a',"LUA",13.5,.05));Check(x.Collapsed&&x.CollapsedAt==R0.AddMinutes(13.5),"queda confirmada");
   x.Read(Rival('a',"LUA",14,9000));Check(x.Collapsed,"volta parcial nao apaga a queda");x.Read(Rival('a',"LUA",15,16000));Check(!x.Collapsed&&x.Returned,"voltou");x.Read(Rival('a',"LUA",16,3001));Check(x.LowAt==null,"acima de um decimo do pico");
   var small=Tracks(Rival('b',"LUA",1,900),Rival('b',"LUA",2,1),Rival('b',"LUA",3,1)).Single();Check(!small.Collapsed,"pool que nunca teve US$ 1.000 nao conta como queda");
   var s=new System.Web.Script.Serialization.JavaScriptSerializer();var back=s.Deserialize<RivalTrack>(s.Serialize(Tracks(Rival('c',"LUA",1,5000)).Single()));Check(!back.Collapsed&&back.LowAt==null&&back.Key==Tracks(Rival('c',"LUA",1,5000)).Single().Key&&Math.Abs((back.LastQuote-R0.AddMinutes(1)).TotalMilliseconds)<2,"ida e volta no arquivo");
  }

  static void RivalGrouping(){
   var now=R0.AddMinutes(60);Func<Token[],RivalTalk,List<RivalGroup>> groups=(t,talk)=>RivalEngine.Groups(Tracks(t),talk,now);
   Check(groups(new[]{Rival('a',"LUA",60,5000),Rival('b',"SOL123",60,5000)},null).Count==0,"nomes diferentes nao se juntam");Check(groups(new[]{Rival('a',"$LUA",60,5000),Rival('b',"lua",60,5000)},null).Single().Rows.Count==2,"mesmo nome com maiuscula e cifrao");
   var chain=new[]{Rival('a',"LUA",60,5000),Rival('b',"LUA",60,5000),Rival('c',"MARTE",60,5000)};chain[1].Name="MARTE";var two=groups(chain,null);Check(two.Count==2&&two.All(x=>x.Rows.Count==2),"semelhanca em cadeia nao junta os tres");
   var pools=new[]{Rival('a',"LUA",60,5000),Rival('a',"LUA",60,5000)};pools[1].Pair="0x"+new string('9',40);Check(groups(pools,null).Count==0,"dois pools do mesmo contrato nao sao rivais");
   var g=groups(new[]{Rival('a',"LUA",60,5000,40000,0),Rival('b',"LUA",60,9000,120000,20),Rival('c',"LUA",60,8000,null,30)},null).Single();
   Check(Row(g,'a').Role==RivalEngine.First&&Row(g,'b').Role==RivalEngine.Later&&Row(g,'b').Signs.Count==1,"vir depois nao e imitar");Check(Row(g,'b').Leader&&g.Rows.Count(r=>r.Leader)==1&&g.Live==3,"maior liquidez");Check(g.Rows.All(r=>r.Share==null),"sem o MC de um deles nao ha fatia");Check(g.Rows.All(r=>r.Cited==null&&r.Missing.Contains("fontes sociais")),"sem cobertura social nao se diz que nao foi citado");
   Check(groups(new[]{Rival('a',"LUA",60,5000,1,0),Rival('b',"LUA",60,5000,1,4)},null).Single().Rows.All(r=>r.Role==RivalEngine.Unclear),"menos de 5 min nao define a ordem");Check(groups(new[]{Rival('a',"LUA",60,5000,1,0),Rival('b',"LUA",60,5000,1,null)},null).Single().Rows.Select(r=>r.Role).OrderBy(x=>x).SequenceEqual(new[]{RivalEngine.Unclear,RivalEngine.First}),"idade desconhecida: so o datado e o primeiro conhecido");g=groups(new[]{Rival('a',"LUA",60,5000,1,0),Rival('b',"LUA",60,5000,1,4),Rival('c',"LUA",60,5000,1,30)},null).Single();Check(Row(g,'a').Role==RivalEngine.Unclear&&Row(g,'b').Role==RivalEngine.Unclear&&Row(g,'c').Role==RivalEngine.Later,"empate no comeco nao esconde quem veio depois");
   // The same maker, or a source that cited another one, adds to coming later.
   var same=new[]{Rival('a',"LUA",60,5000,1,0),Rival('b',"LUA",60,5000,1,20),Rival('c',"LUA",60,5000,1,40),Rival('d',"OUTRO",60,5000,1,40)};same[1].Creator=same[2].Creator="0x"+new string('E',40);same[0].Creator=same[3].Creator="0x"+new string('8',40);g=groups(same,null).Single();
   Check(Row(g,'b').Role==RivalEngine.Copy&&Row(g,'c').Role==RivalEngine.Copy&&Row(g,'a').Role==RivalEngine.First,"mesmo criador e dois indicios");Check(Row(g,'a').Coordination.Single()=="Mesmo criador de contratos com outros nomes","criador repetido fora do grupo");
   var talk1=new RivalTalk();talk1.Cited.Add(Addr('a'));talk1.Subject[Addr('a')]="lua (Emergente)";g=groups(new[]{Rival('a',"LUA",60,5000,1,0),Rival('b',"LUA",60,5000,1,20)},talk1).Single();Check(Row(g,'a').Cited==true&&Row(g,'b').Cited==false&&Row(g,'b').Role==RivalEngine.Copy&&g.Narrative=="lua (Emergente)","citaram outro contrato");
   talk1.Cited.Clear();talk1.Cited.Add(Addr('b'));g=groups(new[]{Rival('a',"LUA",60,5000,1,0),Rival('b',"LUA",60,5000,1,20)},talk1).Single();Check(Row(g,'b').Role==RivalEngine.Later&&Row(g,'a').Role==RivalEngine.First,"o citado que veio depois nao e imitacao");
   Check(RivalTalk.Of(null)==null&&RivalTalk.Of(new SocialReport{Gap=true})==null,"lacuna social nao vira ausencia");
   g=groups(new[]{Rival('a',"LUA",60,5000,1,0),Rival('b',"LUA",60,5000,1,6),Rival('c',"LUA",60,5000,1,7)},null).Single();Check(Row(g,'b').Coordination.Single().Contains("15 min")&&Row(g,'b').Role==RivalEngine.Later,"nascimentos juntos sao coordenacao, nao imitacao");
   // Share of the market cap, now and 30 minutes before.
   var path=new List<Token>();foreach(double m in new[]{25,30,55,60.0}){path.Add(Rival('a',"LUA",m,5000,m<40?75000:50000,0));path.Add(Rival('b',"LUA",m,6000,m<40?25000:50000,20));}g=groups(path.ToArray(),null).Single();Check(Math.Abs(Row(g,'b').Share.Value-50)<1e-9&&Math.Abs(Row(g,'b').ShareBefore.Value-25)<1e-9,"evolucao da fatia: "+Row(g,'b').ShareBefore);
   g=groups(new[]{Rival('a',"LUA",50,5000),Rival('b',"LUA",60,5000)},null).Single();Check(g.Live==1&&Row(g,'a').Share==null&&Row(g,'a').Missing.Contains("cotação recente"),"cotacao velha nao conta como viva");
  }

  // The answer at a time uses only what had arrived by then.
  static void RivalAsOf(){
   var r=new Random(17);var quotes=new List<Token>();foreach(char id in "abcdef")for(double m=r.Next(0,40);m<120;m+=1+r.NextDouble()*3)quotes.Add(Rival(id,r.Next(12)==0?"LUA":"SOLAR",m,r.Next(9)==0?.05:4000+r.Next(9000),20000+r.Next(90000),id-'a'));quotes=quotes.OrderBy(q=>q.Seen).ToList();
   Func<List<RivalGroup>,string> say=g=>string.Join("\n",g.Select(x=>x.Term+x.Live+string.Join(",",x.Rows.Select(w=>w.Track.Address+w.Role+w.State+w.Share+w.Leader+w.Kept+w.Known))));var live=new Dictionary<string,RivalTrack>();int at=0;
   for(double m=5;m<=120;m+=5){var now=R0.AddMinutes(m);while(at<quotes.Count&&quotes[at].Seen<=now){RivalTrack x;string k=ObservationResearch.Key(quotes[at]);if(!live.TryGetValue(k,out x))live[k]=x=RivalTrack.Of(quotes[at]);x.Read(quotes[at++]);}
    Check(say(RivalEngine.Groups(live.Values,null,now))==say(RivalEngine.Groups(Tracks(quotes.Where(q=>q.Seen<=now).ToArray()),null,now)),"igual ao que se sabia no minuto "+m);}
  }

  static RivalEntry Entry(char id,double liquidity=10000,double born=0){var t=Rival(id,"LUA",0,liquidity,50000,-born);t.BuyTax=t.SellTax=0;var g=new RivalRow{Track=Tracks(t).Single(),Role=RivalEngine.First};return RivalEntry.Of(g,ShadowStudy.Start("Concorrentes",t,"teste","R1",5,.06,.8,1,30,20,R0));}
  // Asks every 30 s; the liquidity comes from a function of the minute. NaN = the source did not answer.
  static RivalEntry Run(RivalEntry e,Func<double,double> liquidity,Func<double,double> price,double from=.5,double to=126){for(double m=from;m<=to;m+=.5){double l=liquidity(m);var now=R0.AddMinutes(m);if(double.IsNaN(l)){e.Take(null,null,DateTime.MinValue,now);continue;}var t=Rival('a',"LUA",m,l);t.Address=e.Study.Address;t.Pair=e.Study.Pair;t.Price=e.Study.Entry*price(m);e.Take(ObservationResearch.MarketQuote(t)?t:null,l,t.Seen,now);}return e;}
  static void RivalFates(){
   var e=Run(Entry('a'),m=>10000,m=>1.2);Check(e.Complete&&e.Fate.Values.All(f=>f==RivalEntry.Alive)&&Math.Abs(e.Result("60").Value-20)<1e-6,"seguiu com liquidez");
   e=Run(Entry('a'),m=>m<45?10000:.05,m=>m<45?1.2:.00001);Check(e.Fate["30"]==RivalEntry.Alive&&e.Fate["60"]==RivalEntry.Fallen&&e.Result("60")==-100,"liquidez removida e perda total");Check(e.Study.Quality["60"]=="Extremo bruto nao validado","o Shadow comum deixa esse caso fora da media");
   e=Run(Entry('a'),m=>m<45?10000:0,m=>1);Check(e.Fate["60"]==RivalEntry.Fallen,"liquidez zero tambem e queda");e=Run(Entry('a'),m=>m==45?.05:10000,m=>1);Check(e.Fate["60"]==RivalEntry.Alive,"uma leitura ruim nao e queda");e=Run(Entry('a'),m=>m>20&&m<25?.05:10000,m=>1);Check(e.Fate["30"]==RivalEntry.Alive,"voltou antes da janela");
   e=Run(Entry('a'),m=>m<20?10000:double.NaN,m=>1);Check(e.Fate.Values.All(f=>f==RivalEntry.Blind)&&e.Result("60")==null,"falta de resposta nunca e queda");
   // The program was closed from minute 10 to 100. The fall found on return says nothing about minutes 30 and 60.
   e=Run(Run(Entry('a'),m=>10000,m=>1,.5,10),m=>.05,m=>.00001,100);Check(e.Fate["30"]==RivalEntry.Blind&&e.Fate["60"]==RivalEntry.Blind&&e.Fate["120"]==RivalEntry.Fallen,"queda vista depois nao vale para tras");
   e=Run(Entry('a'),m=>10000,m=>m<20?1:20);Check(e.Fate["60"]==RivalEntry.Alive&&e.Result("60")==null,"alta extrema sem confirmacao nao e resultado");
   var s=new System.Web.Script.Serialization.JavaScriptSerializer();e=s.Deserialize<RivalEntry>(s.Serialize(Run(Entry('a'),m=>10000,m=>1,.5,10)));Check(e.FallenAt==null&&e.LowAt==null,"arquivo nao inventa queda");e=Run(e,m=>10000,m=>1,10.5);Check(e.Complete&&e.Fate["30"]==RivalEntry.Alive,"continua depois de reabrir");
   // Who enters a case does not depend on the price.
   Func<RivalRow[]> rows=()=>"abcdefg".Select((c,i)=>new RivalRow{Track=Tracks(Rival(c,"LUA",60,c=='d'?90000:5000,1000,i==0?50:i==1?-9:i)).Single()}).ToArray();var pick=string.Join("",RivalEngine.Choose(rows(),5).Select(r=>r.Track.Address[2]));Check(pick=="bdace","escolha: "+pick);Check(RivalEngine.Choose(rows().Take(1),5).Count==0,"um so nao e caso");
  }

  static void RivalTable(){
   Func<int,double,double,RivalCase> race=(i,first,second)=>{var c=new RivalCase{Id=""+i,Term="t"+i,Version=RivalEngine.Version,Started=R0};c.Entries.Add(Entry('a',10000,60));c.Entries.Add(Entry('b',20000,5));int k=0;foreach(var e in c.Entries){double v=k++==0?first:second;Run(e,m=>double.IsNaN(v)?double.NaN:v<=-100&&m>10?.05:10000,m=>v<=-100?1:1+v/100);}return c;};
   var all=Enumerable.Range(0,10).Select(i=>race(i,20,-100)).ToList();var now=R0.AddHours(3);Func<string,RivalResults.Row> row=n=>RivalResults.Of(all,60,now).Single(x=>x.Evidence==n);
   var old=row("Pool mais antigo");Check(old.Cases==10&&old.Lasted==100&&old.OthersLasted==0&&old.Ahead==100&&old.Chance==50&&old.Verdict.StartsWith("Poucos casos"),"o mais antigo durou");var big=row("Maior liquidez");Check(big.Lasted==0&&big.OthersLasted==100&&big.Ahead==0,"a maior liquidez caiu");Check(row("Citado por fonte social").Missing==10&&row("Citado por fonte social").Cases==0&&row("Mais holders").Missing==10,"sem a evidencia o caso nao conta");Check(row("Maior market cap").Missing==10,"empate nao aponta ninguem");
   all.Add(race(11,double.NaN,5));Check(row("Pool mais antigo").Inconclusive==1&&row("Pool mais antigo").Cases==10,"sem dados de um lado e inconclusivo");all.Add(race(12,-100,-100));Check(row("Pool mais antigo").Cases==11&&row("Pool mais antigo").Raced==10,"todos cairam: ninguem venceu");
   Check(RivalResults.Of(all,60,R0.AddMinutes(59)).All(x=>x.Cases==0),"resultado so depois da janela");all.ForEach(c=>c.Version="R0");Check(row("Pool mais antigo").Cases==0,"versoes nao se misturam");all.Clear();for(int i=0;i<30;i++)all.Add(race(i,20,10));Check(row("Pool mais antigo").Verdict.StartsWith("Só descritivo"),"trinta casos");
  }

  static void RivalProgram(FakeNet net){
   string dir=NewFolder();net.Pools.Clear();net.Down.Clear();DiagnosticsLog.Init(Path.Combine(dir,"registros"));
   try{
    using(var f=Open(dir)){
     f.StartRivals();f.rivalTimer.Stop();Action tick=()=>{f.rivalTime=DateTime.MinValue;Wait(f.RivalTick());};
     var names=new[]{'a','b','c'};foreach(char c in names){var pool=new FakePool{CA=Addr(c),Pair="0x"+new string(c,39)+"f"};net.Pools.Add(pool);var t=Safe(Quote(pool.Pair,1));t.Address=pool.CA;t.Symbol=t.Name=c=='c'?"SOZINHO":"LUA";t.Age=c=='a'?500:100;f.tokens[t.Address]=t;}
     string books=State(f),key=f.ReplayKey();tick();Check(f.rivalGroups.Count==1&&f.rivalCases.Count==1&&f.rivalCases[0].Entries.Count==2,"um caso com os dois de mesmo nome");Check(f.rivalCases[0].Entries.Select(e=>e.Study.Address).Distinct().Count()==2&&f.rivalCases[0].Entries.All(e=>e.Cited==null),"cada contrato separado, sem afirmar nada social");
     tick();tick();Check(f.rivalCases.Count==1,"nao repete o caso aberto");var entries=f.rivalCases[0].Entries;Check(entries.All(e=>e.Study.Samples>=1),"precos acompanhados: "+string.Join(",",entries.Select(e=>e.Study.Samples)));
     // Only what was asked is marked, and a source that is down changes nothing but the time.
     entries[0].Study.LastAttempt=DateTime.MinValue;var keep=entries[1].Study.LastAttempt=DateTime.UtcNow.AddSeconds(-5);int before=entries[1].Study.Samples;Wait(f.AdvanceRivals());Check(entries[1].Study.LastAttempt==keep&&entries[1].Study.Samples==before&&entries[0].Study.LastAttempt>keep,"quem nao foi consultado nao e marcado");
     Check(State(f)==books&&f.ReplayKey()==key&&f.queues.Count==0&&f.watches.Count==0&&f.shadows.Count==0&&f.socialStudies.Count==0,"motor, carteiras, Shadow e estudos sociais iguais");
     f.SaveRivals();f.closing=true;
    }
    DiagnosticsLog.Close();var log=Rows523(dir,"concorrentes").Where(r=>r.Length==35).ToList();Check(log.Count>=2&&log.Any(r=>r[5]==Addr('a')&&r[10]==RivalEngine.First),"registro por contrato: "+log.Count);Check(Directory.GetFiles(dir,"concorrentes_estudos.csv",SearchOption.AllDirectories).Length==1,"registro dos casos");
    using(var f=Open(dir)){f.StartRivals();f.rivalTimer.Stop();Check(f.rivalCases.Count==1&&f.rivalTracks.Count==3&&!f.rivalFault&&f.rivalCases[0].Entries.All(e=>e.FallenAt==null&&!f.rivalTracks[ObservationResearch.Key(e.Study.Address,e.Study.Pair,e.Study.Dex)].Collapsed),"caso e memoria voltam depois de reabrir");f.closing=true;}
    foreach(var file in Directory.GetFiles(dir,"concorrentes.json*"))File.WriteAllText(file,"{quebrado");using(var f=Open(dir)){f.StartRivals();f.rivalTimer.Stop();Check(f.rivalFault&&!f.storageFault,"arquivo ilegivel nao bloqueia o agente");f.ReviewRivals(DateTime.UtcNow);f.SaveRivals();Check(File.ReadAllText(f.RivalFile())=="{quebrado"&&f.rivalCases.Count==0,"arquivo preservado e sem casos novos");f.closing=true;}
   }finally{DiagnosticsLog.Close();net.Pools.Clear();}Directory.Delete(dir,true);
  }

  // Runs the study over one recorded session of a diagnostic, in order of arrival: `Testes.exe --concorrentes <session folder> [start, UTC]`. Nothing is asked to the internet.
  // The diagnostic has prices only for what the program was already following, so many results stay without data. That is not a fall.
  internal static int RivalReplay(string folder,string start){
   Func<string,DateTime> at=s=>DateTime.Parse(s,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal);Func<string,double?> num=s=>{double v;return double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out v)?(double?)v:null;};var from=start==null?DateTime.MinValue:at(start);
   Func<string,IEnumerable<Dictionary<string,string>>> read=name=>Directory.GetFiles(folder,name+"*.csv").Where(x=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(x),"^"+name+@"(-\d+)?\.csv$")).SelectMany(x=>{string[] head=null;return CsvFile.Rows(new StreamReader(x)).Select(r=>{var a=r.ToArray();if(head==null){head=a;return null;}var d=new Dictionary<string,string>();for(int i=0;i<head.Length&&i<a.Length;i++)d[head[i].TrimStart('\uFEFF')]=a[i];return d;}).Where(d=>d!=null).ToList();});
   var name1=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);var age=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);foreach(var d in read("token_lifecycle")){name1[d["ca"]]=d["token"];var a=num(d["idade_min"]);if(a.HasValue&&!age.ContainsKey(d["ca"])&&d["cotacao_utc"]!="")age[d["ca"]]=at(d["cotacao_utc"]).AddMinutes(-a.Value);}
   var events=new List<KeyValuePair<DateTime,Dictionary<string,string>>>();foreach(var n in new[]{"quotes","security_audit"})foreach(var d in read(n)){var t=at(d["data_utc"]);if(t>=from)events.Add(new KeyValuePair<DateTime,Dictionary<string,string>>(t,d));}
   var tracks=new Dictionary<string,RivalTrack>(StringComparer.OrdinalIgnoreCase);var last=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase);var cases=new List<RivalCase>();DateTime next=DateTime.MinValue;bool all=Environment.GetEnvironmentVariable("TODOS")!=null;int most=0,noRoom=0,copies=0;List<RivalGroup> groups=null;var labels=new Dictionary<string,int>();
   foreach(var e in events.OrderBy(e=>e.Key)){
    var d=e.Value;Token t;string key;if(d.ContainsKey("preco")){
     string ca=d["ca"];if(!name1.ContainsKey(ca)||d["cotacao_utc"]=="")continue;var seen=at(d["cotacao_utc"]);t=new Token{Address=ca,Pair=d["par"],Dex=d["dex"],Source=d["fonte"],Symbol=name1[ca],Name=name1[ca],Price=num(d["preco"]),MC=num(d["mc"]),Liquidity=num(d["liquidez"]),Volume=num(d["vol5m"]),Buys=num(d["buy5m"]),Sells=num(d["sell5m"]),Seen=seen,FirstSeen=seen};DateTime b;if(age.TryGetValue(ca,out b)&&b<=seen)t.Age=(seen-b).TotalMinutes;key=ObservationResearch.Key(t);
     if(all||d["contexto"]=="Scanner"||d["contexto"]=="Monitor"){RivalTrack x;if(!tracks.TryGetValue(key,out x))tracks[key]=x=RivalTrack.Of(t);Token before;if(last.TryGetValue(key,out before)){t.Creator=before.Creator;t.Holders=before.Holders;t.Top=before.Top;t.SecuritySeen=before.SecuritySeen;}x.Read(t);last[key]=t;}
     foreach(var x in cases.SelectMany(c=>c.Entries).Where(x=>!x.Complete&&ObservationResearch.Key(x.Study.Address,x.Study.Pair,x.Study.Dex)==key))x.Take(ObservationResearch.MarketQuote(t)?t:null,t.Liquidity,t.Seen,e.Key);
    }else{key=ObservationResearch.Key(d["ca"],d["par"],d["dex"]);if(last.TryGetValue(key,out t)&&d["consulta_goplus_utc"]!=""){var m=System.Text.RegularExpressions.Regex.Match(d["goplus_recebido"],"creator_address=(0x[0-9a-fA-F]{40})");if(m.Success)t.Creator=m.Groups[1].Value;t.Holders=(int?)num(d["holders"]);t.Top=num(d["top_eoa"]);t.SecuritySeen=at(d["consulta_goplus_utc"]);tracks[key].Read(t);}}
    if(e.Key<next)continue;next=e.Key.AddSeconds(30);var now=e.Key;foreach(var x in cases.SelectMany(c=>c.Entries).Where(x=>!x.Complete))x.Take(null,null,DateTime.MinValue,now);groups=RivalEngine.Groups(tracks.Values,null,now);most=Math.Max(most,groups.Count);
    var busy=new HashSet<string>(cases.Where(c=>!c.Complete).SelectMany(c=>c.Entries).Select(x=>ObservationResearch.Key(x.Study.Address,x.Study.Pair,x.Study.Dex)),StringComparer.OrdinalIgnoreCase);var open=new HashSet<string>(cases.Where(c=>!c.Complete||now-c.Started<TimeSpan.FromMinutes(130)).Select(c=>c.Term));noRoom=0;
    foreach(var g in groups){if(open.Contains(g.Term))continue;var pick=RivalEngine.Choose(g.Rows.Where(r=>!r.Track.Collapsed&&!r.Track.LowAt.HasValue&&r.Track.Liquidity>=RivalFloor&&now-r.Track.LastQuote<=TimeSpan.FromSeconds(60)&&ObservationResearch.MarketQuote(last[r.Track.Key])),RivalPerCase);if(pick.Count<2||pick.Any(r=>busy.Contains(r.Track.Key)))continue;if(busy.Count+pick.Count>RivalSlots){noRoom++;continue;}
     var c=new RivalCase{Term=g.Term,Version=RivalEngine.Version,Started=now};foreach(var r in pick){c.Entries.Add(RivalEntry.Of(r,ShadowStudy.Start("Concorrentes",last[r.Track.Key],"diagnostico",RivalEngine.Version,5,.06,.8,1,30,20,now)));busy.Add(r.Track.Key);}cases.Add(c);open.Add(g.Term);}
   }
   var end=events.Max(e=>e.Key);foreach(var g in groups)foreach(var r in g.Rows){int n;labels.TryGetValue(r.Role,out n);labels[r.Role]=n+1;if(r.Coordination.Any(x=>x.StartsWith("Mesmo criador de")))copies++;}
   Console.WriteLine("contratos "+tracks.Values.Select(x=>x.Address).Distinct(StringComparer.OrdinalIgnoreCase).Count()+", nomes repetidos "+groups.Count+" (maximo "+most+"), quedas de liquidez confirmadas "+tracks.Values.Count(x=>x.Collapsed)+", linhas com criador repetido "+copies);Console.WriteLine("papeis: "+string.Join(", ",labels.Select(x=>x.Key+" "+x.Value)));
   var entries=cases.SelectMany(c=>c.Entries).ToList();Console.WriteLine("casos "+cases.Count+", contratos nos casos "+entries.Count+", concluidos "+cases.Count(c=>c.Complete));foreach(int h in RivalEntry.Horizons){string k=h.ToString();Console.WriteLine(h+" min: "+string.Join(", ",entries.Where(x=>x.Fate.ContainsKey(k)).GroupBy(x=>x.Fate[k]).OrderBy(g=>g.Key).Select(g=>g.Key+" "+g.Count())));
    foreach(var x in RivalResults.Of(cases,h,end))Console.WriteLine("  "+x.Evidence+": casos "+x.Cases+", sem dados "+x.Missing+", inconclusivos "+x.Inconclusive+", escolhido com liquidez "+Fmt.Pct(x.Lasted,0)+", outros "+Fmt.Pct(x.OthersLasted,0)+", na frente "+Fmt.Pct(x.Ahead,0)+" de "+x.Raced+", acaso "+Fmt.Pct(x.Chance,0));}
   foreach(var g in groups.OrderByDescending(g=>g.Rows.Count).Take(6))Console.WriteLine(g.Term+": "+g.Rows.Count+" contratos, "+g.Live+" com liquidez, "+g.Fallen+" sem; primeiro "+string.Join("",g.Rows.Where(r=>r.Order==RivalEngine.First).Select(r=>r.Track.Address.Substring(0,8)+" "+r.State)));return 0;
  }

  // Made-up rivals for the screenshots: a first contract that fell, one that lives, an exact copy by the same maker and one without data.
  void DemoRivals(){
   StartRivals();rivalTimer.Stop();var now=DateTime.UtcNow;Action<char,double,double[],double,int?,string> add=(id,born,path,mc,holders,maker)=>{RivalTrack x=null;for(int i=0;i<path.Length;i++){var t=Rival(id,"LUA NOVA",0,path[i],mc*(1+i*.1));t.Seen=t.FirstSeen=now.AddMinutes((i-path.Length+1)*10);t.Age=born-(path.Length-1-i)*10;t.Holders=holders+i*9;t.SecuritySeen=t.Seen;t.Top=holders.HasValue?(double?)22:null;t.Creator=maker;if(x==null)x=RivalTrack.Of(t);x.Read(t);}rivalTracks[x.Key]=x;};
   string m1="0x"+new string('7',40);add('1',190,new double[]{12000,18000,16000,.2,.2},9000,null,null);add('2',150,new double[]{9000,15000,22000,31000},180000,310,m1);add('3',70,new double[]{8000,8200,7900},42000,55,m1);add('4',52,new double[]{5000,5100},21000,null,null);
   rivalGroups=RivalEngine.Groups(rivalTracks.Values,null,now);for(int i=0;i<12;i++){var c=new RivalCase{Id=""+i,Term="demo"+i,Version=RivalEngine.Version,Started=R0};c.Entries.Add(Entry('a',10000,60));c.Entries.Add(Entry('b',20000,5));int k=i;foreach(var e in c.Entries){int n=k++;Run(e,m=>n%3==0&&m>10?.05:10000,m=>n%3==0?1:1+n/50.0);}rivalCases.Add(c);}
   RenderRivals();RenderRivalDetail();
  }

  static void RivalLoad(){
   var all=new List<RivalTrack>();for(int i=0;i<RivalEngine.Cap;i++){var t=Rival('a',"N"+(char)('A'+i%26)+(char)('A'+i/26%26)+(i%3==0?"X":"YZ"),60,5000+i,1000+i,i%50);t.Address="0x"+i.ToString("x40");t.Pair="0x"+(i+100000).ToString("x40");all.Add(Tracks(t).Single());}
   var clock=Stopwatch.StartNew();var g=RivalEngine.Groups(all,null,R0.AddMinutes(60));double first=clock.Elapsed.TotalMilliseconds;clock.Restart();RivalEngine.Groups(all,null,R0.AddMinutes(60));Console.WriteLine("  "+all.Count+" contratos, "+g.Count+" nomes: "+first.ToString("0")+" ms na primeira vez, "+clock.Elapsed.TotalMilliseconds.ToString("0")+" ms depois");clock.Restart();int size=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(new RivalSave{Tracks=all}).Length;Console.WriteLine("  gravacao: "+clock.Elapsed.TotalMilliseconds.ToString("0")+" ms, "+size/1024+" KB");Check(first<3000,"cabe no intervalo");
  }
 }
}
