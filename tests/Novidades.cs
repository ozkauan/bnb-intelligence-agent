using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Incremental diagnostics (Frente G). The data here are fictitious. The tool at the end reads real packages from a folder outside the repository.
 public partial class MainForm {
  static Dictionary<string,Action> News524(){return new Dictionary<string,Action>{{"novidades cortes",NewsCuts},{"novidades conteudo",NewsContents},{"novidades integridade",NewsIntegrity},{"novidades exportacao",NewsExport}};}

  // A folder with logs in the format of the program. Session, tokens, prices and times are invented.
  sealed class FakeLogs {
   public const string S1="20300101-000000-aaaaaaaa",S2="20300102-000000-bbbbbbbb";public readonly string Root;public string Session=S1;public DateTime Now=new DateTime(2030,1,1,0,0,0,DateTimeKind.Utc);public double Skipped;public int Cycle;
   public FakeLogs(string root){Root=root;}
   public string At(string file){return Path.Combine(Root,Session,file+".csv");}
   public void Line(string file,string header,params object[] cells){string path=At(file);Directory.CreateDirectory(Path.GetDirectoryName(path));if(!File.Exists(path))File.AppendAllText(path,"data_utc,sessao,"+header+"\r\n");File.AppendAllText(path,string.Join(",",new object[]{Now,Session}.Concat(cells).Select(DiagnosticsLog.Cell))+"\r\n");}
   public void Beat(string kind="Heartbeat",int lag=20){Line("system_health","evento,cpu_pct,ram_bytes,logs_omitidos,shadow_omitidos,maior_atraso_tela_ms,storage_fault,shadow_fault",kind,1.5,300e6,0,Skipped,lag,false,false);}
   public void Funnel(int all,int curve){Line("funil","carteira,ciclo,avaliados,negociaveis,curva,momentum","Carteira unica",++Cycle,all,1,curve,all-curve);}
   public void Call(string source,string outcome,int ms,bool error=false){Line("api_health","fonte,endpoint,ids_publicos,status,latencia_ms,tamanho_resposta,erro,resposta_vazia,resultado",source,"x","",error?"HTTP 503":"HTTP OK / JSON",ms,10,error,false,outcome);}
   public void Decision(string ca,bool passed,object honey,string token="FICTICIO"){Line("decisions","ca,token,motivo_final,mercado,honeypot,candles",ca,token,"Nenhum perfil: Momentum nao confirmado",passed?"OK":"Sem volume",honey,30);}
   public void Trade(string wallet,string ca,bool buy,double price,double part,double cost,double got,double? pnl,double? total,string why,double fees,string token="FICTICIO"){
    Line("position_events","carteira,evento,ca,par,dex,preco,fracao,custo,recebido,pnl,posicao_total,motivo,fonte,cotacao_utc",wallet,buy?"Compra virtual":"Venda virtual",ca,ca,"pancakeswap",price,part,cost,got,pnl,total,why,"x",Now);
    Line("custos","carteira,evento,ca,par,token,custo_total",wallet,buy?"Compra":"Venda",ca,ca,token,fees);}
   public DeltaResult Cut(DeltaPoint from,int seq,string raw=null,string snapshot=null){return DeltaReader.Run(new DeltaInput{Files=LogFileRef.In(Root),Base=from,At=Now,Session=Session,Build="999",Engine="VTESTE",Seq=seq,RawTo=raw,Snapshot=snapshot});}
  }
  static string[] Lines(DeltaResult r,string title){var s=r.Sections.Single(x=>x.Title==title);return s.Rows.Select(x=>string.Join("|",x)).Concat(s.Notes).ToArray();}

  // Cuts at any place, also in the middle of a line, never repeat nor skip a line, and the parts joined are the original files.
  static void NewsCuts(){
   string dir=NewFolder();var logs=new FakeLogs(Path.Combine(dir,"r"));var random=new Random(5);DeltaPoint point=null;var joined=new Dictionary<string,byte[]>();int rows=0,seq=0,beats=0,evaluated=0,calls=0,opened=0,ended=0;double result=0;string ca=Addr('a');bool inside=false;byte[] rest=null;string open=null;
   for(int i=1;i<=1200;i++){
    logs.Now=logs.Now.AddSeconds(10);if(i%3==0)logs.Beat(i%6==0?"Ciclo finalizado":"Heartbeat");logs.Funnel(40,20);logs.Call("fonte","util",100+i%50);if(i%2==0)logs.Decision(ca,true,0);
    if(i%100==20){logs.Trade("Carteira unica",ca,true,1,1,5,4.8,null,null,"Momentum",.1);inside=true;opened++;}if(i%100==50)logs.Trade("Carteira unica",ca,false,1.5,.5,2.5,3.5,1,null,"Saida virtual: take profit parcial",.1);if(i%100==80){logs.Trade("Carteira unica",ca,false,1.2,1,2.5,2.75,.25,1.25,"Saida virtual: Trailing stop",.1);inside=false;}
    if(random.Next(12)!=0&&i!=1200)continue;
    // Sometimes the cut falls while a line is being written.
    if(random.Next(3)==0&&i!=1200){open=logs.At("quotes");File.AppendAllText(open,File.Exists(open)?"":"data_utc,sessao,preco\r\n");string line="\""+logs.Now.ToString("o")+"\",\""+logs.Session+"\",\"1.25\"\r\n";int half=random.Next(1,line.Length-2);File.AppendAllText(open,line.Substring(0,half));rest=Encoding.UTF8.GetBytes(line.Substring(half));}
    string raw=Path.Combine(dir,"n"+(++seq));var r=logs.Cut(point,seq,raw);bool alone=r.Problems.All(p=>p.Contains("última linha incompleta"));Check(alone&&(rest!=null)==(r.Problems.Count==1),"corte "+seq+": "+string.Join("; ",r.Problems));Check(r.Point.Previous==(point==null?"":point.Id),"cadeia");point=r.Point;rows+=r.NewRows;foreach(var s in r.Point.Stats){beats+=s.Beats;evaluated+=s.Evaluated;calls+=s.Api.Count==0?0:s.Api["fonte"].Asked;}
    Check(point.Memory.Lots.Count==(inside?1:0),"posicao aberta atravessa o corte "+seq);foreach(var x in r.Sections.Where(x=>x.Title=="Posições encerradas").SelectMany(x=>x.Rows)){ended++;result+=double.Parse(x[8].Replace("$",""),CultureInfo.InvariantCulture);Check(x[10]=="$0.3000","custos das tres ordens: "+x[10]);}
    if(Directory.Exists(raw))foreach(var f in Directory.GetFiles(raw,"*.csv",SearchOption.AllDirectories)){string name=f.Substring(raw.Length+1).Replace('\\','/');var b=File.ReadAllBytes(f);byte[] old;if(joined.TryGetValue(name,out old)){int h=Array.IndexOf(b,(byte)'\n')+1;b=old.Concat(b.Skip(h)).ToArray();}joined[name]=b;}
    if(rest!=null){using(var s=new FileStream(open,FileMode.Append))s.Write(rest,0,rest.Length);rest=null;}
   }
   var last=logs.Cut(point,++seq,Path.Combine(dir,"n"+seq));rows+=last.NewRows;string end=Path.Combine(dir,"n"+seq);if(Directory.Exists(end))foreach(var f in Directory.GetFiles(end,"*.csv",SearchOption.AllDirectories)){var b=File.ReadAllBytes(f);string name=f.Substring(end.Length+1).Replace('\\','/');byte[] old;joined[name]=joined.TryGetValue(name,out old)?old.Concat(b.Skip(Array.IndexOf(b,(byte)'\n')+1)).ToArray():b;}
   var files=Directory.GetFiles(logs.Root,"*.csv",SearchOption.AllDirectories);Check(seq>40&&files.Length==joined.Count&&files.All(f=>File.ReadAllBytes(f).SequenceEqual(joined[f.Substring(logs.Root.Length+1).Replace('\\','/')])),"as partes juntas sao os arquivos originais, byte a byte");
   int total=files.Sum(f=>File.ReadAllLines(f).Length-1);Check(rows==total&&beats==400&&evaluated==48000&&calls==1200,"cada linha em um so corte: "+rows+" de "+total);Check(opened==12&&ended==12&&Math.Abs(result-15)<1e-9,"cada posicao encerra em um so corte: "+ended+", "+result);
   var nothing=logs.Cut(last.Point,seq+1);Check(nothing.NewRows==0&&nothing.Files.Count==0&&nothing.Text.Contains("0 compras, 0 vendas"),"sem nada novo, o corte sai vazio");
   // The same files give the same text in any language of Windows, and in any order in which the disk lists them.
   var culture=Thread.CurrentThread.CurrentCulture;var texts=new List<string>();foreach(var c in new[]{"pt-BR","en-US","tr-TR"}){Thread.CurrentThread.CurrentCulture=new CultureInfo(c);var x=DeltaReader.Run(new DeltaInput{Files=LogFileRef.In(logs.Root).Reverse().ToArray(),At=logs.Now,Session=logs.Session,Build="999",Engine="VTESTE",Seq=1});texts.Add(x.Text+x.Json+x.Manifest+x.Point.Id);}Thread.CurrentThread.CurrentCulture=culture;Check(texts.Distinct().Count()==1,"resultado identico em qualquer idioma");
   Directory.Delete(dir,true);
  }

  static void NewsContents(){
   string dir=NewFolder();var logs=new FakeLogs(Path.Combine(dir,"r"));string a=Addr('a'),b=Addr('b');Action<int,int,int,Func<int,object>> hour=(curve,slow,bad,honey)=>{for(int i=0;i<200;i++){logs.Now=logs.Now.AddSeconds(18);logs.Beat("Ciclo finalizado");logs.Funnel(40,curve);logs.Call("fonte",i<bad?"erro HTTP":"util",slow,i<bad);logs.Decision(Addr('c'),true,honey(i));}};
   Action<bool,int> config=(auto,stop)=>{string key="k"+auto+stop;var c=ConfigRecord.Cells(key,"{\"version\":\"V\",\"time_utc\":\""+logs.Now.Ticks+"\",\"auto_paper\":"+(auto?"true":"false")+",\"stop\":"+stop+",\"profiles\":[{\"Name\":\"P\",\"MinLiq\":3}],\"key\":\""+key+"\"}");logs.Line("configuration_changes",ConfigRecord.Header,c);};
   config(false,30);hour(20,100,1,i=>0);logs.Line("falhas","origem,tipo,detalhe","Tela","NullReferenceException","x");logs.Trade("Carteira unica",a,true,1,1,5,4.8,null,null,"Momentum",.1,"NOME|`<b>\u202e muito comprido para caber aqui");var one=logs.Cut(null,1);
   Check(one.NewFaults==2&&one.Text.Contains("Sem corte anterior, todas aparecem como inéditas")&&one.Text.Contains("sem período anterior para comparar"),"primeiro corte");Check(one.Point.Memory.Lots.Single().Symbol=="NOMEb muito comprido"&&!one.Text.Contains("\u202e"),"nome de token limpo: "+one.Point.Memory.Lots.Single().Symbol);
   // The same behaviour is not a change.
   hour(20,100,1,i=>0);var two=logs.Cut(one.Point,2);Check(two.Text.Contains("limites de triagem: nenhuma.")&&two.Text.Contains("nenhuma mudança.")&&two.NewFaults==0&&!two.Text.Contains("*\r\n"),"nada mudou: "+string.Join("; ",Lines(two,"Resumo")));Check(two.Text.Contains("| 100.0% |")&&Lines(two,"Posições abertas no corte").Single().Contains(":L2"),"a posicao aberta continua listada, com o registro da compra");
   // Everything moves at once: rejections, one source, coverage, configuration and a new kind of fault.
   config(true,25);hour(30,300,40,i=>i<100?(object)0:null);logs.Line("falhas","origem,tipo,detalhe","Tela","NullReferenceException","x");logs.Line("falhas","origem,tipo,detalhe","Rede","IOException","x");logs.Line("rpc_issues","metodo,codigo","eth_getLogs","-32602");logs.Beat("Ciclo falhou",1500);
   logs.Trade("Carteira unica",a,false,2,1,5,8,3,3,"Saida virtual: Trailing stop",.2);logs.Trade("Moderado",b,true,1,1,5,4.8,null,null,"Narrativa",.1,"OUTRO");var three=logs.Cut(two.Point,3);string text=three.Text;
   Check(text.Contains("etapa curva: 50.0% → 7")&&text.Contains("cobertura de honeypot: 100.0% → 50.0%")&&text.Contains("- fonte: 200 consultas, 99.5% úteis")&&text.Contains("Maior atraso da tela: 20 ms → 1500 ms"),"mudancas marcadas: "+string.Join("; ",Lines(three,"Resumo")));
   Check(Lines(three,"Alterações de configuração").Count()==2&&text.Contains("auto_paper | False | True")&&text.Contains("stop | 30 | 25")&&text.Contains("A configuração mudou entre os períodos"),"so os parametros que mudaram");
   Check(three.NewFaults==4&&Lines(three,"Exceções").Count(x=>x.Contains("|sim|"))==4&&Lines(three,"Exceções").Single(x=>x.Contains("Tela, NullReferenceException")).Contains("|não|"),"excecao inedita separada da conhecida: "+three.NewFaults);
   Check(Lines(three,"Posições encerradas").Single().Contains("+$3.00")&&Lines(three,"Posições abertas no corte").Single().StartsWith("OUTRO|")&&three.Problems.Count==0,"encerrada em uma carteira, aberta em outra");
   // Each reference leads to the line it names.
   foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text.Replace("arquivo.csv:L10",""),@"([a-z_0-9-]+\.csv):L(\d+)")){string file=Path.Combine(logs.Root,logs.Session,m.Groups[1].Value);int n=int.Parse(m.Groups[2].Value);var all=File.ReadAllLines(file);Check(n>=2&&n<=all.Length,"referencia existe: "+m.Value);}
   int at=int.Parse(System.Text.RegularExpressions.Regex.Match(Lines(three,"Exceções").Single(x=>x.Contains("Rede, IOException")),@"falhas\.csv:L(\d+)").Groups[1].Value);Check(File.ReadAllLines(logs.At("falhas"))[at-1].Contains("Rede"),"e e a linha certa");Check(text.Length<12000,"resumo curto: "+text.Length);
   // Another session: its counters start from zero and its open positions come from the previous one.
   logs.Session=FakeLogs.S2;logs.Now=logs.Now.AddHours(5);for(int i=0;i<4;i++){logs.Now=logs.Now.AddSeconds(20);logs.Beat();}logs.Trade("Moderado",b,false,2,1,5,8,3,3,"Saida virtual: Stop loss",.2);var four=logs.Cut(three.Point,4);
   Check(four.Point.Stats.Single().Session==FakeLogs.S2&&four.Problems.Count==0&&!four.Text.Contains("Lacuna de")&&four.Point.Memory.Lots.Count==0&&four.Text.Contains("na sessão "+FakeLogs.S1)&&Lines(four,"Posições encerradas").Single().StartsWith("OUTRO|"),"reinicio nao e lacuna da sessao, e a posicao segue: "+string.Join("; ",four.Problems));
   // Only the session of the program is read in the first cut. The others are marked, and that is said.
   var first=logs.Cut(null,1);Check(first.Point.Stats.Single().Session==FakeLogs.S2&&first.Files.Count(f=>f.estado.StartsWith("marcado"))>=6&&first.Text.Contains("As sessões anteriores estão só no diagnóstico completo")&&first.Problems.Single().StartsWith("Venda sem a compra nos registros lidos"),"primeiro corte com sessoes antigas");Directory.Delete(dir,true);
  }

  static void NewsIntegrity(){
   string dir=NewFolder();var logs=new FakeLogs(Path.Combine(dir,"r"));string a=Addr('a');Action<int> run=n=>{for(int i=0;i<n;i++){logs.Now=logs.Now.AddSeconds(15);logs.Beat();logs.Call("fonte","util",50+i);logs.Line("quotes","preco",i);}};run(50);logs.Line("falhas","origem,tipo,detalhe","A","B","C");var one=logs.Cut(null,1);Check(one.Problems.Count==0,"sem problemas");
   Func<DeltaResult,string,bool> says=(r,x)=>r.Problems.Any(p=>p.Contains(x));Func<string,DeltaResult> next=what=>logs.Cut(one.Point,2);string quotes=logs.At("quotes"),health=logs.At("system_health");
   Action<string,Action,Action<DeltaResult>> with=(name,change,check)=>{var keep=Directory.GetFiles(logs.Root,"*",SearchOption.AllDirectories).ToDictionary(f=>f,File.ReadAllBytes);var now=logs.Now;change();check(next(name));foreach(var f in Directory.GetFiles(logs.Root,"*",SearchOption.AllDirectories))File.Delete(f);foreach(var f in keep)File.WriteAllBytes(f.Key,f.Value);logs.Now=now;};
   with("alterado",()=>{run(10);var b=File.ReadAllBytes(quotes);b[b.Length/2]=(byte)'9';if(File.ReadAllBytes(quotes)[b.Length/2]==(byte)'9')b[b.Length/2]=(byte)'8';File.WriteAllBytes(quotes,b);},r=>Check(says(r,"o trecho já exportado mudou")&&r.Files.Single(f=>f.arquivo.EndsWith("quotes.csv")).estado=="alterado"&&r.Point.Stats[0].Rows["quotes"]<=11,"trecho alterado, sem contar duas vezes"));
   with("encolheu",()=>{var l=File.ReadAllLines(quotes);File.WriteAllLines(quotes,l.Take(20));},r=>Check(says(r,"ficou menor")&&r.Point.Stats[0].Rows.Count==0,"arquivo menor"));
   with("ausente",()=>File.Delete(quotes),r=>Check(says(r,"não existe mais")&&r.Files.Single().estado=="ausente","arquivo ausente"));
   with("parte",()=>{run(2);File.WriteAllText(quotes.Replace("quotes.csv","quotes-3.csv"),File.ReadAllText(quotes));},r=>Check(says(r,"quotes: falta a parte 2"),"parte faltando"));
   with("repetida",()=>{logs.Line("quotes","preco",7);logs.Line("quotes","preco",7);},r=>Check(r.Files.Single().linhas_repetidas==1&&r.NewRows==2&&r.Text.Contains("Linhas novas idênticas a outra do mesmo arquivo: 1"),"linha repetida contada e anotada"));
   with("relogio",()=>{logs.Now=logs.Now.AddMinutes(-9);logs.Line("quotes","preco",7);},r=>Check(says(r,"1 linhas com horário anterior"),"relogio voltou"));
   with("hora certa",()=>logs.Line("relogio","atraso_do_computador_s,corrigido",1.5,false),r=>Check(r.NewFaults==0&&!r.Text.Contains("fora da hora"),"diferenca pequena de relogio nao e excecao"));
   with("hora errada",()=>logs.Line("relogio","atraso_do_computador_s,corrigido",190.2,true),r=>Check(r.NewFaults==1&&r.Text.Contains("fora da hora dos servidores"),"relogio errado aparece no resumo"));
   with("formato",()=>File.AppendAllText(quotes,"lixo\r\n\"a\",\"b\"\r\n"),r=>Check(says(r,"2 linhas com formato inesperado")&&!r.Point.Stats[0].Rows.ContainsKey("quotes"),"linhas ilegiveis fora das contas"));
   with("cauda",()=>{run(1);File.AppendAllText(quotes,"\"2030-01-01T");},r=>Check(says(r,"última linha incompleta")&&r.Point.Files.Single(f=>f.Name.EndsWith("quotes.csv")).Bytes<new FileInfo(quotes).Length,"linha cortada"));
   with("silencio",()=>{logs.Now=logs.Now.AddMinutes(12);run(3);},r=>Check(r.Text.Contains("Lacuna de 735 s sem batida")&&r.Point.Stats[0].UpHours<.02,"lacuna de batidas"));
   with("registros",()=>{logs.Line("lacunas","inicio_utc,fim_utc,causa,registros_omitidos",logs.Now,logs.Now.AddMinutes(3),"falha de gravacao",41);},r=>Check(says(r,"41 linhas não gravadas (falha de gravacao)"),"lacuna dos registros"));
   with("compra dupla",()=>{logs.Trade("Moderado",a,true,1,1,5,4.8,null,null,"Momentum",.1);logs.Now=logs.Now.AddSeconds(1);logs.Trade("Moderado",a,true,1,1,5,4.8,null,null,"Momentum",.1);},r=>Check(says(r,"Compra repetida sem venda total antes")&&r.Point.Memory.Lots.Count==1,"compra repetida"));
   with("conta",()=>{logs.Trade("Moderado",a,true,1,1,5,4.8,null,null,"Momentum",.1);logs.Now=logs.Now.AddSeconds(1);logs.Trade("Moderado",a,false,1,1,5,6,1,2.5,"x",.1);},r=>Check(says(r,"não fecha"),"resultado que nao fecha"));
   // The books are the truth: a trade that only one side has is a problem.
   string shot=Path.Combine(dir,"foto");Directory.CreateDirectory(shot);Action<string[],string[]> photo=(trades,open)=>{File.WriteAllLines(Path.Combine(shot,"operacoes.csv"),new[]{"carteira,data_utc,ca,lado"}.Concat(trades));File.WriteAllLines(Path.Combine(shot,"estabilidade_posicoes.csv"),new[]{"carteira,token,ca"}.Concat(open));};
   logs.Now=logs.Now.AddSeconds(5);logs.Trade("Moderado",a,true,1,1,5,4.8,null,null,"Momentum",.1);string stamp=logs.Now.ToString("yyyy-MM-ddTHH:mm:ss.fff'0000Z'"),trade="\"Moderado\",\""+stamp+"\",\""+a+"\",\"Compra virtual\"";logs.Now=logs.Now.AddSeconds(5);logs.Beat();
   photo(new[]{trade},new[]{"\"Moderado\",\"X\",\""+a+"\""});var good=logs.Cut(one.Point,2,null,shot);Check(good.Problems.Count==0&&good.Text.Contains("As 1 conferem"),"carteira e registros iguais: "+string.Join("; ",good.Problems));photo(new string[0],new string[0]);var bad=logs.Cut(one.Point,2,null,shot);Check(says(bad,"não estão na carteira")&&says(bad,"ausente da carteira"),"so nos registros");photo(new[]{trade,trade.Replace(a,Addr('b'))},new[]{"\"Moderado\",\"X\",\""+a+"\"","\"Moderado\",\"Y\",\""+Addr('b')+"\""});bad=logs.Cut(one.Point,2,null,shot);Check(says(bad,"não estão em position_events")&&says(bad,"sem compra nos registros"),"so na carteira");
   // The log line is written a moment before the order gets its own time. The two are the same event, and a second order close to it is not.
   Func<DateTime,string> row=x=>"\"Moderado\",\""+x.ToString("yyyy-MM-ddTHH:mm:ss.fff'0000Z'")+"\",\""+a+"\",\"Compra virtual\"";var bought=logs.Now.AddSeconds(-5);string held="\"Moderado\",\"X\",\""+a+"\"";
   foreach(var late in new[]{-40,3,40}){photo(new[]{row(bought.AddMilliseconds(late))},new[]{held});var near=logs.Cut(one.Point,2,null,shot);Check(near.Problems.Count==0&&near.Text.Contains("As 1 conferem"),"mesma ordem com "+late+" ms de diferenca: "+string.Join("; ",near.Problems));}
   photo(new[]{row(bought.AddMilliseconds(3)),row(bought.AddMilliseconds(900))},new[]{held});var close=logs.Cut(one.Point,2,null,shot);Check(close.Problems.Single().StartsWith("1 operações da carteira"),"segunda ordem sem registro, logo depois da primeira");
   // The next cut does not ask again for an order of the previous one, even when its time is after its log line.
   var past=logs.Cut(one.Point,2);logs.Now=logs.Now.AddSeconds(15);logs.Beat();photo(new[]{row(bought.AddMilliseconds(3))},new[]{held});var later=logs.Cut(past.Point,3,null,shot);Check(later.Problems.Count==0,"ordem do corte anterior nao vira falta: "+string.Join("; ",later.Problems));
   // The position list of the wallets wins over the monitoring file, which only knows a position after its first evaluation.
   photo(new[]{row(bought)},new string[0]);Func<string[],DeltaResult> with2=h=>DeltaReader.Run(new DeltaInput{Files=LogFileRef.In(logs.Root),Base=one.Point,At=logs.Now,Session=logs.Session,Seq=2,Snapshot=shot,Held=h});Check(with2(new[]{"Moderado|"+a}).Problems.Count==0&&says(with2(new string[0]),"ausente da carteira"),"posicao comprada agora, ainda sem avaliacao");
   // Compression does not change a file. A file that cannot be read keeps its old cut, and the next export brings the lines.
   var two=logs.Cut(one.Point,2);Check(LogArchive.Pack(quotes)&&!File.Exists(quotes),"arquivo compactado");var packed=logs.Cut(two.Point,3);Check(packed.NewRows==0&&packed.Problems.Count==0&&packed.Unchanged.Any(x=>x.EndsWith("quotes.csv")),"compactar nao e mudanca");var whole=logs.Cut(one.Point,3);Check(whole.NewRows==two.NewRows,"o compactado e lido igual");
   var files=LogFileRef.In(logs.Root);File.Move(health,health+".fora");var hidden=DeltaReader.Run(new DeltaInput{Files=files,Base=one.Point,At=logs.Now,Session=logs.Session,Seq=2});File.Move(health+".fora",health);Check(hidden.Problems.Any(p=>p.Contains("não pôde ser lido")),"arquivo inacessivel");var after=logs.Cut(hidden.Point,3);Check(after.Point.Stats.Single().Beats==two.Point.Stats.Single().Beats,"as linhas vem na exportacao seguinte");
   Directory.Delete(dir,true);
  }

  static void Pump(System.Threading.Tasks.Task t){while(!t.IsCompleted){Application.DoEvents();Thread.Sleep(3);}t.Wait();}
  static void NewsExport(){
   string dir=NewFolder(),log=Path.Combine(dir,"registros");DiagnosticsLog.Close();DiagnosticsLog.Init(log);int n=0;Action<int> write=k=>{for(int i=0;i<k;i++)DiagnosticsLog.Write("quotes","contexto,preco","teste "+n++,1.5);};Func<string,string> open=zip=>{string to=zip+".aberto";DiagnosticZip.Extract(zip,to);return to;};
   Func<string,string[]> rows=at=>Directory.Exists(Path.Combine(at,"novos"))?Directory.GetFiles(Path.Combine(at,"novos"),"quotes.csv",SearchOption.AllDirectories).SelectMany(f=>File.ReadAllLines(f).Skip(1)).ToArray():new string[0];
   using(var f=Open(dir)){
    write(300);DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Teste","Senha","api_key=abcdefghijklmnop123456");
    // The screen thread only takes the cut. 600 files of earlier sessions, half of them compressed, must not hold it.
    for(int i=0;i<600;i++){string old=Path.Combine(log,"20290101-000000-"+(i/30).ToString("x8"),"f"+i+".csv");Directory.CreateDirectory(Path.GetDirectoryName(old));File.WriteAllText(old,"data_utc,sessao,x\r\n"+string.Concat(Enumerable.Repeat("\"2029-01-01T00:00:00.0000000Z\",\"a\",\"1\"\r\n",120)));if(i%2==0)LogArchive.Pack(old);}
    string shot=Path.Combine(dir,"corte");Directory.CreateDirectory(shot);f.LoadNews();var watch=System.Diagnostics.Stopwatch.StartNew();var cut=f.CutNews(shot,null,"teste");watch.Stop();Console.WriteLine("  corte de "+cut.Files.Length+" registros: "+watch.ElapsedMilliseconds+" ms na tela");Check(cut.Files.Length>=602&&watch.ElapsedMilliseconds<500,"corte rapido: "+watch.ElapsedMilliseconds+" ms");
    // Lines written while the package is being made belong to the next one.
    string a=Path.Combine(dir,"a.zip");var task=f.ExportNewsTo(a);Check(f.exporting&&!f.newsButton.Enabled,"uma exportacao por vez");write(50);Pump(task);string A=open(a);Check(new[]{"RESUMO.txt","resumo.json","manifesto.json","LEIA-ME.txt","operacoes.csv","configuration.json","integridade.txt"}.All(x=>File.Exists(Path.Combine(A,x)))&&!f.exporting&&f.newsButton.Enabled,"pacote das novidades");
    Check(rows(A).Length==300,"so o que existia no corte: "+rows(A).Length);Check(!Directory.GetFiles(A,"*",SearchOption.AllDirectories).Any(x=>File.ReadAllText(x).Contains("abcdefghijklmnop")),"credencial removida");Check(f.news.Points.Count==1&&File.Exists(f.NewsPath()),"corte gravado");
    // Reading the summary and a failed export leave the point where it was.
    string id=f.news.Points[0].Id;var look=f.NewsText();Pump(look);Check(look.Result.Contains("consulta, sem mover o corte")&&f.news.Points.Count==1,"copiar nao move o corte");Pump(f.ExportNewsTo(Path.Combine(dir,"nao","existe","b.zip")));Check(f.news.Points.Count==1&&f.news.Points[0].Id==id&&!f.exporting,"falha nao move o corte");
    string b=Path.Combine(dir,"b.zip");Pump(f.ExportNewsTo(b));string B=open(b);Check(rows(B).Length==50&&f.news.Points.Count==2&&f.news.Points[1].Previous==id,"o seguinte traz so o resto: "+rows(B).Length);
    // The complete package still has everything, also brings the summary, and is a point like the others.
    write(20);string c=Path.Combine(dir,"c.zip");Pump(f.ExportTo(c));string C=open(c);Check(Directory.GetFiles(Path.Combine(C,"sessoes"),"quotes.csv",SearchOption.AllDirectories).Sum(x=>File.ReadAllLines(x).Length-1)==370&&File.Exists(Path.Combine(C,"RESUMO.txt"))&&File.Exists(Path.Combine(C,"observacoes.csv"))&&!Directory.Exists(Path.Combine(C,"novos")),"diagnostico completo continua inteiro");Check(f.news.Points.Count==3&&f.news.Points[2].Kind=="completo"&&f.exportDiagnosticButton.Enabled,"e move o corte");
    // A lost package can be made again from an earlier point.
    write(5);f.newsFrom.SelectedIndex=2;string d=Path.Combine(dir,"d.zip");Pump(f.ExportNewsTo(d));string D=open(d);Check(rows(D).Length==75&&f.news.Points.Last().Previous==id&&f.news.Points.Last().Seq==4,"desde um corte anterior: "+rows(D).Length);
    for(int i=0;i<DeltaState.Keep+2;i++)Pump(f.ExportNewsTo(Path.Combine(dir,"x"+i+".zip")));Check(f.news.Points.Count==DeltaState.Keep&&f.newsFrom.Items.Count==DeltaState.Keep,"guarda os ultimos cortes");f.closing=true;
   }
   // After a restart the chain goes on, and the new session is read from its first line.
   DiagnosticsLog.Close();Thread.Sleep(1100);DiagnosticsLog.Init(log);n=0;using(var f=Open(dir)){write(7);string e=Path.Combine(dir,"e.zip");Pump(f.ExportNewsTo(e));string E=open(e);Check(rows(E).Length==7&&f.news.Points.Last().Seq==DeltaState.Keep+7&&File.ReadAllText(Path.Combine(E,"RESUMO.txt")).Contains(", anterior "),"reinicio continua a sequencia: "+rows(E).Length+", "+f.news.Points.Last().Seq);f.closing=true;}
   // The cut of the logs: what is written after it, in the same file or in a new one, is not in it. A file that was compressed meanwhile keeps the size of the cut.
   write(20);var mark=DiagnosticsLog.Cut();string now=mark.Folder;long size=mark.Sizes.Single(x=>x.Key.EndsWith("quotes.csv")).Value;write(20);DiagnosticsLog.Flush();File.WriteAllText(Path.Combine(now,"nascido.csv"),"\"data_utc\"\r\n");var seen=LogFileRef.At(mark);Check(seen.Single(x=>x.Name.EndsWith("quotes.csv")&&x.Session==Path.GetFileName(now)).Length==size&&!seen.Any(x=>x.Name.EndsWith("nascido.csv"))&&seen.Any(x=>x.Session!=Path.GetFileName(now)),"corte dos registros");File.Delete(Path.Combine(now,"nascido.csv"));
   DiagnosticsLog.Close();string past=Path.Combine(now,"quotes.csv"),plain=File.ReadAllText(past);Check(LogArchive.Pack(past)&&LogFileRef.At(mark).Single(x=>x.Name.EndsWith("quotes.csv")&&x.Session==Path.GetFileName(now)).Length==size,"compactado depois do corte");using(var r=new StreamReader(LogFileRef.In(log).Single(x=>x.Name.EndsWith("quotes.csv")&&x.Session==Path.GetFileName(now)).Open()))Check(r.ReadToEnd()==plain,"um registro que ja estava compactado e lido por dentro");DiagnosticsLog.Close();Thread.Sleep(1100);DiagnosticsLog.Init(log);n=0;write(7);
   // An unreadable control is kept aside. The next package covers the whole session again: longer, and nothing is lost.
   foreach(var x in Directory.GetFiles(dir,"diagnosticos-novidades-v1.json*"))File.WriteAllText(x,"{quebrado");using(var f=Open(dir)){string g=Path.Combine(dir,"g.zip");Pump(f.ExportNewsTo(g));Check(rows(open(g)).Length==7&&f.news.Points.Single().Previous==""&&Directory.GetFiles(dir,"diagnosticos-novidades-v1.json*.ilegivel-*").Length>=1,"controle ilegivel guardado");f.closing=true;}
   DiagnosticsLog.Close();Directory.Delete(dir,true);
  }

  // --novidades <first package, open, or -> <second package, open> <output folder>: the summary of the first, the news of the second.
  internal static int NewsTool(string first,string second,string to){
   DeltaPoint point=null;int seq=0;foreach(var stage in new[]{first,second}){
    if(stage=="-")continue;var clock=System.Diagnostics.Stopwatch.StartNew();var files=LogFileRef.In(Path.Combine(stage,"sessoes"));string read=File.ReadAllText(Path.Combine(stage,"LEIA-ME.txt"));Func<string,string> after=x=>{int i=read.IndexOf(x,StringComparison.Ordinal)+x.Length;return read.Substring(i,read.IndexOfAny(new[]{'\r','\n',' '},i)-i);};
    var i2=new DeltaInput{Files=files,Base=point,At=DateTime.Parse(after("Exportacao UTC: "),CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal),Session=after("Sessao atual: "),Build=after("build "),Engine=after("BNB Intelligence "),Seq=++seq,Snapshot=stage,RawTo=point==null?null:Path.Combine(to,"novos")};
    var r=DeltaReader.Run(i2);string dir=Path.Combine(to,"n"+seq);Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"RESUMO.txt"),r.Text,new UTF8Encoding(true));File.WriteAllText(Path.Combine(dir,"resumo.json"),r.Json);File.WriteAllText(Path.Combine(dir,"manifesto.json"),r.Manifest);point=r.Point;Console.WriteLine("nº "+seq+": "+r.NewRows+" linhas novas, "+r.Text.Length+" caracteres, "+r.Problems.Count+" problemas, "+clock.ElapsedMilliseconds+" ms, corte "+point.Id);
   }return 0;
  }
 }
}
