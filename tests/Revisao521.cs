// Pontos da revisao independente do PR 8. Todas as credenciais daqui sao marcadores inventados para o teste.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,string> Prints(string root){using(var h=SHA256.Create())return Directory.GetFiles(root,"*",SearchOption.AllDirectories).ToDictionary(f=>f,f=>{using(var s=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))return Convert.ToBase64String(h.ComputeHash(s));});}
  static string Text521(string root,string end){return File.ReadAllText(Directory.GetFiles(root,"*",SearchOption.AllDirectories).Single(f=>f.Replace('\\','/').EndsWith(end,StringComparison.Ordinal)));}

  // The final ZIP is opened again and every entry is read.
  static void Export521(){
   string data=NewFolder(),root=Path.Combine(data,"logs");DiagnosticsLog.Init(root);var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
   string[] marks={"MARCAUM","MARCADOIS","MARCATRES","MARCAQUATRO","MARCACINCO","MARCASEIS","MARCASETE","MARCAOITO","MARCANOVE","MARCADEZ","MARCAONZE","MARCADOZE","MARCATREZE"};
   string old=Path.Combine(root,"20200101-000000-antiga"),packed=Path.Combine(root,"20200102-000000-antiga");Directory.CreateDirectory(old);Directory.CreateDirectory(packed);
   // Older session: short field, column with a sensitive name, authorization without a long value, active formulas and a real negative number.
   File.WriteAllText(Path.Combine(old,"falhas.csv"),"data_utc,origem,senha,detalhe,valor\r\n1,\"senha=MARCAUM\",MARCADOIS,\"Authorization: Basic MARCATRES\",-2.5\r\n2,\"=1+1\",,\"  @SUM(A1)\",\"-3+4\"\r\n3,\"texto, com virgula\r\ne linha\",,\"aspas \"\"duplas\"\"\",7\r\n");
   string cut="{\"version\":\"V\",\"key\":\"k\",\"x\":\""+new string('a',1500);File.WriteAllText(Path.Combine(old,"configuration_changes.csv"),"config_key,config_json\r\nk,\""+cut.Substring(0,1500).Replace("\"","\"\"")+"\"\r\n");
   string body="a,b\r\n"+string.Concat(Enumerable.Range(0,3000).Select(i=>i+",\"linha "+(i==1500?"password: MARCAQUATRO":"comum")+"\"\r\n"));string zipped=Path.Combine(packed,"decisions.csv");File.WriteAllText(zipped,body);Check(LogArchive.Pack(zipped)&&!File.Exists(zipped),"arquivo compactado de preparo");
   // This session: complete configuration with a secret inside, and an error text.
   string config=json.Serialize(new Dictionary<string,object>{{"version","V7.3"},{"key","k"},{"api_key","MARCACINCO"},{"n",1.5}});DiagnosticsLog.Write("configuration_changes",ConfigRecord.Header,new FullText("k"),new FullText(config),2,config.Length,ConfigRecord.Hash(config));DiagnosticsLog.Write("falhas","origem,detalhe","teste","cookie='MARCASEIS'; fim");DiagnosticsLog.Write("numeros","valor,texto",-4.25,"-1+2");DiagnosticsLog.Flush();
   var before=Prints(root);string stage=Path.Combine(data,"copia"),zip=Path.Combine(data,"final.zip");Directory.CreateDirectory(stage);DiagnosticsLog.Snapshot(Path.Combine(stage,"sessoes"));
   File.WriteAllText(Path.Combine(stage,"notas.txt"),"linha um\r\nsecret = MARCASETE\r\nseed phrase: MARCAOITO casa rio sol\r\n-----BEGIN PRIVATE KEY-----\r\nMARCANOVE\r\n-----END PRIVATE KEY-----\r\nlinha final");
   File.WriteAllText(Path.Combine(stage,"dados.json"),"{\"ok\":1,\"password\":12345,\"lista\":[{\"auth_token\":\"MARCADEZ\"}],\"secret\":[\"MARCAONZE\",{\"a\":\"b\"}],\"texto\":\"{\\\"senha\\\":\\\"MARCADOZE\\\"}\",\"vazio\":null}");
   File.WriteAllText(Path.Combine(stage,"quebrado.json"),"{\"secret\":[\"MARCATREZE\"");File.WriteAllText(Path.Combine(stage,"outro.bin"),"conteudo");
   var r=ExportCleaner.Finish(stage,DiagnosticsLog.Session,zip);string open=Path.Combine(data,"aberto");DiagnosticZip.Extract(zip,open);var files=Directory.GetFiles(open,"*",SearchOption.AllDirectories);
   foreach(var f in files){string text=File.ReadAllText(f);foreach(var m in marks)Check(!text.Contains(m),m+" nao pode sair em "+Path.GetFileName(f));Check(!text.Contains("12345"),"numero secreto removido em "+Path.GetFileName(f));
    if(f.EndsWith(".json",StringComparison.Ordinal))json.DeserializeObject(text);if(!f.EndsWith(".csv",StringComparison.Ordinal))continue;var rows=CsvFile.Rows(new StringReader(text.TrimStart('\uFEFF'))).ToArray();Check(rows.All(x=>x.Length==rows[0].Length),"CSV valido: "+Path.GetFileName(f));Check(rows.All(x=>x.All(c=>!ExportCleaner.Active(c))),"nenhuma formula ativa em "+Path.GetFileName(f));}
   var kept=CsvFile.Rows(new StringReader(Text521(open,"20200101-000000-antiga/falhas.csv"))).ToArray();Check(kept[1][4]=="-2.5"&&kept[2][4]=="'-3+4"&&kept[2][1]=="'=1+1"&&kept[3][1]=="texto, com virgula\r\ne linha"&&kept[3][3]=="aspas \"duplas\"","numero negativo e texto comum preservados");
   Check(kept[1][2]==Secrets.Mark&&kept[2][2]=="","coluna sensivel vazia continua vazia");Check(CsvFile.Rows(new StringReader(Text521(open,"decisions.csv"))).Count()==3001,"arquivo que estava compactado sai completo");
   var row=CsvFile.Rows(new StringReader(Text521(open,DiagnosticsLog.Session+"/configuration_changes.csv"))).ToArray()[1];string clean=row[3];Check(ConfigRecord.State(clean,row[6])=="valida"&&int.Parse(row[5])==clean.Length&&clean.Contains("V7.3"),"configuracao limpa continua valida e com hash coerente");
   Check(Text521(open,"notas.txt").Contains("linha um")&&Text521(open,"notas.txt").Contains("linha final"),"TXT guarda o restante");Check(!files.Any(f=>f.EndsWith("quebrado.json")||f.EndsWith("outro.bin"))&&r.Excluded.Count==2,"o que nao pode ser limpo fica fora");
   string report=Text521(open,"integridade.txt");Check(report.Contains("Fora do ZIP: quebrado.json")&&report.Contains("cortadas em 1500")&&r.Cleaned>0&&r.Neutralized==3,"relatorio explica: "+report);
   var after=Prints(root);Check(before.Count==after.Count&&before.All(x=>after[x.Key]==x.Value),"nenhum arquivo original mudou");
   foreach(var x in new[]{"Contrato 0x"+new string('a',40)+" com token: PEPE","Aguardando auditoria GoPlus","basic information","V7.3|profiles-v2|5","https://api.dexscreener.com/latest/dex/tokens/x","{\"secreta\":null}"})Check(!Secrets.Found(x),"texto comum fica como esta: "+x);
   DiagnosticsLog.Close();Directory.Delete(data,true);
  }

  static void Quota521(){
   string data=NewFolder();using(var f=Open(data)){
    string root=Path.Combine(data,"registros");DiagnosticsLog.Init(root);string session=Path.Combine(root,DiagnosticsLog.Session);f.lastConfig=null;f.CaptureConfiguration();Check(f.lastConfig!=null&&!f.configWaiting,"configuracao inicial gravada");int saved=f.configsSaved;
    try{
     DiagnosticsLog.Quota=400000;int n=0;while(DiagnosticsLog.Write("teste","n,texto",n,new string('y',200)))n++;Check(DiagnosticsLog.Problem==DiagnosticsLog.Fault.Full&&n>500,"cota atingida depois de "+n);
     f.amount.Value=7;f.lastConfig="anterior";f.CaptureConfiguration();Check(f.lastConfig=="anterior"&&f.configWaiting&&f.configsSaved<=saved+0,"configuracao recusada nao conta como gravada");Check(!DiagnosticsLog.Write("teste","n,texto",-1,"perdida"),"sem espaco a gravacao diz que falhou");long lost=DiagnosticsLog.Dropped;Check(lost>=2,"descartes contados: "+lost);
     Check(LogArchive.PackClosed(()=>false)>0,"arquivos da propria sessao podem ser compactados");Check(DiagnosticsLog.Write("teste","n,texto",n,"voltou"),"a gravacao volta sem reiniciar");f.CaptureConfiguration();Check(!f.configWaiting&&f.configsSaved==saved+1&&f.lastConfig!="anterior","configuracao pendente gravada");Check(DiagnosticsLog.Dropped==lost&&DiagnosticsLog.Gaps.Length==1&&DiagnosticsLog.Gaps[0].Contains("limite"),"contador e lacuna preservados");
     // The disk refuses the writes: freeing space changes nothing, and the recording waits until a real write works.
     DiagnosticsLog.Quota=DiagnosticsLog.Limit;DiagnosticsLog.Retry=TimeSpan.Zero;for(int i=0;i<5;i++)DiagnosticsLog.Write("disco","n",i);DiagnosticsLog.Broken=x=>true;Check(!DiagnosticsLog.Flush()&&DiagnosticsLog.Problem==DiagnosticsLog.Fault.Error,"falha de gravacao e outro estado");DiagnosticsLog.Freed(100000);Check(!DiagnosticsLog.Write("disco","n",99)&&DiagnosticsLog.Problem==DiagnosticsLog.Fault.Error,"espaco livre nao resolve erro de disco");
     f.amount.Value=8;f.CaptureConfiguration();Check(f.configWaiting,"configuracao espera o disco");DiagnosticsLog.Broken=null;Check(DiagnosticsLog.Write("disco","n",100)&&DiagnosticsLog.Gaps.Length==2,"disco de volta: "+string.Join(" / ",DiagnosticsLog.Gaps));f.CaptureConfiguration();Check(!f.configWaiting,"configuracao gravada depois do erro");DiagnosticsLog.Flush();
     // Everything that came back is in the ZIP.
     string stage=Path.Combine(data,"copia"),zip=Path.Combine(data,"x.zip"),open=Path.Combine(data,"aberto");DiagnosticsLog.Snapshot(Path.Combine(stage,"sessoes"));var r=ExportCleaner.Finish(stage,DiagnosticsLog.Session,zip);DiagnosticZip.Extract(zip,open);
     Func<string,string[][]> rows=name=>Directory.GetFiles(open,name+"*.csv",SearchOption.AllDirectories).SelectMany(x=>CsvFile.Rows(new StringReader(File.ReadAllText(x))).Skip(1)).ToArray();Check(r.Problems.Count==0,"ZIP sem problemas: "+r.Text());
     Check(rows("teste").Any(x=>x[3]=="voltou")&&rows("teste").Length==n+1&&rows("disco").Any(x=>x[2]=="100"),"linhas novas no ZIP");Check(rows("lacunas").Length==2&&rows("lacunas").Any(x=>x[4]=="limite de armazenamento")&&rows("lacunas").Any(x=>x[4]=="falha de gravacao"),"lacunas no ZIP");
     var configs=rows("configuration_changes").Select(x=>ConfigRecord.Read(x[3])).ToArray();Check(configs.Any(c=>Convert.ToDecimal(c["amount"])==7)&&configs.Any(c=>Convert.ToDecimal(c["amount"])==8),"as duas configuracoes pendentes estao no ZIP");
    }finally{DiagnosticsLog.Quota=DiagnosticsLog.Limit;DiagnosticsLog.Broken=null;DiagnosticsLog.Retry=TimeSpan.FromSeconds(10);}f.closing=true;
   }DiagnosticsLog.Close();Directory.Delete(data,true);
  }

  static ServiceState Good521(DateTime now){return new ServiceState{Scanner=true,Exits=true,Records=true,Collection=now,MonitorPass=now};}
  static void Run521(StabilityLog s,DateTime from,double hours,Func<DateTime,ServiceState> state=null){int n=(int)Math.Round(hours*120);for(int i=0;i<=n;i++){var now=from.AddSeconds(30*i);if(i>0&&i%2==0)s.Add(now,h=>h.Cycles++);s.Beat(now,(state??Good521)(now));}}
  static void StabilityRuns521(){
   var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};var t0=new DateTime(2026,1,5,10,17,30,DateTimeKind.Utc);Func<StabilityLog,string,StabilityLog> reopen=(old,number)=>new StabilityLog(number){Data=js.Deserialize<StabilityData>(js.Serialize(old.Data))};
   var a=new StabilityLog("A");Run521(a,t0,71);Check(!a.Complete,"71 horas nao bastam");Run521(a,t0.AddHours(71).AddSeconds(30),1);Check(a.Complete&&a.Verdict.Contains("build A: concluída"),"72 horas seguidas concluem a validacao de A: "+a.Verdict);
   // It began at 10:17:30. The totals are those of the stretch, not of the hours of the clock.
   var trades=new[]{new Trade{Side="Compra virtual",Time=t0.AddMinutes(-5)},new Trade{Side="Venda virtual",Pnl=-1,Time=t0.AddHours(2)},new Trade{Side="Compra virtual",Time=t0.AddHours(73)}};var run=a.Official;Check(run.Start.ToUniversalTime()==t0&&Same(run.Totals.ValidSeconds,run.Length.TotalSeconds)&&run.Totals.Cycles==71*60+60,"totais do periodo efetivo: "+run.Totals.Cycles);
   string report=a.Report(trades);Check(report.Contains("de 05/01/2026 10:17 a")&&report.Substring(0,report.IndexOf("2. OUTRAS")).Contains("0 compras, 1 vendas"),"relatorio usa inicio e fim do trecho");
   // Another version: the record of A stays, B starts from zero.
   var b=reopen(a,"B");b.Beat(t0.AddHours(80),Good521(t0.AddHours(80)));Check(!b.Complete&&b.Official.Length==TimeSpan.Zero&&b.Data.Runs.Single().Build=="A"&&b.Data.Runs[0].Complete,"B nao herda a validacao de A");Check(b.Best.TotalHours>=72&&b.Data.BestBuild=="A"&&b.OpenTime.Contains("build A")&&b.Verdict.Contains("build B: pendente"),"recorde de A com a build de origem: "+b.OpenTime);
   Check(b.Report(new Trade[0]).Contains("Build A: concluida")&&b.Report(new Trade[0]).Contains("VALIDACAO OPERACIONAL DA BUILD B"),"relatorio separa as builds");var csv=CsvFile.Rows(new StringReader(b.RunsCsv(new Trade[0]))).ToArray();Check(csv.Length==3&&csv.All(x=>x.Length==csv[0].Length)&&csv[1][0]=="A"&&csv[1][6]=="True"&&csv[2][0]=="B"&&csv[2][6]=="False","CSV das validacoes: "+b.RunsCsv(new Trade[0]));
   Run521(b,t0.AddHours(80).AddSeconds(30),72);Check(b.Complete&&b.Data.Runs.Any(x=>x.Build=="A"),"B conclui com o proprio tempo");var again=reopen(b,"B");again.Beat(t0.AddHours(160),Good521(t0.AddHours(160)));Check(again.Complete&&again.Current.Length==TimeSpan.Zero,"reiniciar B guarda a validacao ja concluida");
   // The program open without the expected services never validates.
   Func<string,Action<ServiceState>,StabilityLog> bad=(why,change)=>{var s=new StabilityLog("C");Run521(s,t0,73,now=>{var x=Good521(now);change(x);return x;});Check(!s.Complete&&s.Official==null&&s.Best.TotalHours>=73&&s.Verdict.Contains(why),why+": "+s.Verdict);return s;};
   bad("scanner desligado",x=>x.Scanner=false);bad("monitor de saídas desligado",x=>x.Exits=false);bad("registros omitidos",x=>x.Records=false);bad("scanner sem resposta útil",x=>x.Collection=t0.AddHours(-1));bad("monitor de saídas sem funcionar",x=>x.MonitorPass=t0.AddHours(-1));bad("primeira passagem do monitor",x=>x.MonitorPass=DateTime.MinValue);
   var c=new StabilityLog("C");Run521(c,t0,10);DateTime t1=t0.AddHours(10);for(int i=1;i<=30;i++){var x=Good521(t1.AddSeconds(30*i));x.Collection=t1;c.Beat(t1.AddSeconds(30*i),x);if(i==10)Check(c.Current!=null,"falha curta de coleta e tolerada");}Check(c.Current==null&&c.Data.Stops.Single().Reason.Contains("sem resposta útil")&&c.Official.Length<TimeSpan.FromHours(10.1),"falha persistente encerra o trecho");Run521(c,t1.AddMinutes(20),1);Check(c.Current!=null&&c.Official.Length>c.Current.Length&&c.Data.Hours.Sum(h=>h.Stops.Values.Sum())==1,"a coleta de volta abre outro trecho");
   // One lost line is enough to end the stretch.
   var lost=Good521(t1.AddMinutes(81));lost.Records=false;c.Beat(t1.AddMinutes(80).AddSeconds(30),lost);Check(c.Current==null&&c.Waiting=="registros omitidos","perda de registro encerra o trecho");
   foreach(int gap in new[]{89,90,91}){var g=new StabilityLog("D");Run521(g,t0,1);var next=t0.AddHours(1).AddSeconds(gap);g.Beat(next,Good521(next));bool broke=gap>90;Check(g.Data.Hours.Sum(h=>h.Interruptions)==(broke?1:0)&&(g.Current.Length==TimeSpan.Zero)==broke&&(g.Streak==TimeSpan.Zero)==broke,"lacuna de "+gap+" s");if(broke)Check(g.Data.Stops.Single().Text.Contains("91 s"),"motivo mostra a lacuna");}
   var row=b.Values(b.Data.Hours[0],new Trade[0]);Check(row.Length==StabilityLog.Header.Split(',').Length,"colunas do relatorio por hora");
   // The same on the screen, with the program itself giving the state of the services.
   string data=NewFolder();using(var f=Open(data)){f.stability.Data=js.Deserialize<StabilityData>(js.Serialize(a.Data));f.Go("Diagnósticos",4);f.autoScan.Checked=false;f.HealthHeartbeat("teste");f.RenderStability();Check(!f.stability.Complete&&f.stability.Waiting=="scanner desligado"&&f.stabilityNote.Text.Contains("pendente")&&f.stabilityNote.Text.Contains("build A"),"tela separa recorde e validacao: "+f.stabilityNote.Text);
    f.autoScan.Checked=true;f.exitSwitch.Checked=true;f.services.Collection=f.services.MonitorPass=DateTime.UtcNow;f.droppedSeen=DiagnosticsLog.Dropped;f.HealthHeartbeat("teste");Check(f.stability.Current!=null||f.stability.Waiting=="registros omitidos"&&DiagnosticsLog.Stopped,"servicos funcionando iniciam a validacao: "+f.stability.Waiting);f.closing=true;Check(f.journal.Store.Flush(),"o historico terminou de gravar antes de apagar a pasta");}Directory.Delete(data,true);
  }

  static void Origin521(){
   Func<Token> token=()=>{var x=Safe(Quote(PoolA,1));x.Dev=100;x.Holders=1;x.Top=null;x.Buys=29;return x;};Func<Token,string,FieldEvidence> field=(x,k)=>DataTrace.Fields(x).FirstOrDefault(e=>e.Key==k);
   // Both sources answered: each number keeps its own source, time, block and address.
   var t=token();t.SecuritySeen=DateTime.UtcNow.AddSeconds(-50);var read=DateTime.UtcNow.AddSeconds(-10);t.HolderVerified=new HolderProof{Address=CA,Pair=PoolA,Dex=Dex,CreatorAddress=t.Creator,State="Verificado",Seen=read,Top=5.7,ProviderTop=6,CreatorBalance=0,Block="0x87231a1"};
   var go=field(t,"criador");var rpc=field(t,"criador_rpc");Check(go.Source=="GoPlus"&&go.Value==Fmt.Pct(100)&&go.Block==null&&go.Seen==t.SecuritySeen&&go.Address==CA&&go.State==EvidenceState.Divergent,"linha da GoPlus sem o bloco do RPC");Check(rpc.Source=="RPC BNB"&&rpc.Value==Fmt.Pct(0)&&rpc.Received=="0%"&&rpc.Block==DataTrace.Block("0x87231a1")&&rpc.Seen==read&&rpc.Address==t.Creator&&rpc.State==EvidenceState.Verified&&rpc.Extra,"linha do RPC com valor, hora, bloco e endereco dela");
   Check(field(t,"top").Block!=null&&field(t,"top_rpc").Block!=null&&field(t,"top_honeypot").Source=="Honeypot.is"&&field(t,"top_honeypot").Block==null,"Top 10 so do RPC");t.Top=20;Check(field(t,"top").Block==null&&field(t,"top_goplus").Value==Fmt.Pct(20)&&field(t,"top_goplus").Block==null&&field(t,"top_rpc").Value==Fmt.Pct(5.7)&&field(t,"top_rpc").Block!=null,"Top 10 misto detalha as contribuicoes");
   int counted=DataTrace.Fields(t).Count(x=>!x.Extra);Check(DataTrace.Indicators(t,new List<Blocker>())[0].Text.EndsWith("de "+counted,StringComparison.Ordinal),"contribuicoes nao entram duas vezes na cobertura");Check(DataTrace.Contradictions(t).Any(c=>c.Key=="creator"&&c.Direct),"100% contra 0% e divergencia direta");
   // Without the RPC there is only a sign, and nobody knows the date of the reading.
   t=token();var signs=DataTrace.Contradictions(t);Check(signs.Count==2&&signs.All(c=>!c.Direct),"sem RPC so ha indicios");string all=string.Join(" ",signs.Select(c=>c.Text));Check(!all.Contains("nascimento")&&all.Contains("não informa a data")&&all.Contains("mesma carteira")&&!all.Contains("compradores"),"o texto nao afirma a idade nem compradores: "+all);Check(field(t,"criador").State==EvidenceState.Doubtful&&!field(t,"criador").Valid&&field(t,"criador_rpc")==null,"campo suspeito, nao divergente");
   Check(DataTrace.Indicators(t,Blockers.Contract(t,45,10))[4].Text=="suspeita"&&DataTrace.Indicators(t,Blockers.Contract(t,45,10))[4].Mood==Mood.Bad,"indicio nao vira seguranca");
   // Many purchases of one wallet: normal creator share, one holder. A sign, never a proof.
   t=token();t.Dev=2;Check(DataTrace.Contradictions(t).Single().Key=="holders"&&!DataTrace.Contradictions(t)[0].Direct,"29 compras podem ser de uma carteira");t.HolderVerified=new HolderProof{Address=CA,Pair=PoolA,Dex=Dex,CreatorAddress=t.Creator,State="Verificado",Seen=DateTime.UtcNow,Top=5,CreatorBalance=2,EOAs=12,Block="0x10"};Check(DataTrace.Contradictions(t).Single().Direct,"12 carteiras lidas na rede contradizem 1 holder");
   using(var f=Open(NewFolder())){foreach(var name in ProfileNames.Concat(new[]{W}))f.ViewBook(name,()=>Check(f.Reject(token())!=null,"o bloqueio continua em "+name));f.Go("Investigador");f.evidencePages.Index=4;f.RenderTrace(token());Func<Token,string> line=x=>f.Report(x).Decision.Single(d=>d.Label.EndsWith("Concentração acima do limite",StringComparison.Ordinal)).Label;var both=token();both.HolderVerified=new HolderProof{Address=CA,Pair=PoolA,Dex=Dex,CreatorAddress=both.Creator,State="Verificado",Seen=DateTime.UtcNow,Top=5,CreatorBalance=0,EOAs=12,Block="0x10"};Check(line(token()).StartsWith("Suspeita",StringComparison.Ordinal)&&line(both).StartsWith("Contradição",StringComparison.Ordinal),"painel separa suspeita de contradicao");Check(f.traceNote.Text.StartsWith("Indício",StringComparison.Ordinal)&&!f.traceNote.Text.Contains("Divergência observada"),"tela diz indicio: "+f.traceNote.Text);f.closing=true;}
   // Percentiles join up to 512 samples of EACH endpoint.
   var one=new ApiHealthRow();var two=new ApiHealthRow();for(int i=0;i<2000;i++)one.Take(ApiOutcome.Usable,100,1,DateTime.UtcNow);for(int i=0;i<100;i++)two.Take(ApiOutcome.Usable,900,1,DateTime.UtcNow);var sum=SourceHealth.Of("x",new[]{one,two});Check(one.Samples.Count==512&&two.Samples.Count==100&&sum.Median==100&&sum.P95==900&&Same(sum.Mean.Value,(512*100+100*900)/612.0),"amostra por endpoint: "+sum.Mean);
   // A held position whose sale is blocked has no break-even price, unless the money already came back.
   string data=NewFolder();using(var f=Open(data)){var p=f.Hold(W);var x=Safe(Quote(PoolA,.8));f.tokens[CA]=x;f.TrackQuotes(new[]{x});var c=f.CostsOfIn(W,p);Check(c.BreakEven>0,"venda livre tem alta para empatar: "+c.BreakEven);foreach(bool honey in new[]{true,false}){x=Safe(Quote(PoolA,.8));if(honey)x.Honey=1;else x.CannotSell=1;f.tokens[CA]=x;f.TrackQuotes(new[]{x});c=f.CostsOfIn(W,p);Check(!c.BreakEven.HasValue&&c.Exit!=null&&c.Note.Contains("bloqueada"),"venda bloqueada: empate indisponivel, "+c.BreakEven+" "+c.Note);}p.Proceeds=p.InitialCost+1;Check(f.CostsOfIn(W,p).BreakEven==0,"valor ja recuperado continua recuperado");f.closing=true;}Directory.Delete(data,true);
  }

  static void Rule521(){
   string data=NewFolder();using(var f=Open(data)){
    f.strategyMode.SelectedItem=W;Func<FunnelRow> row=()=>f.BuildFunnel(W).Rows.Single(r=>r.Token.Address==CA);var t=Safe(Quote(PoolA,1));t.Dev=100;t.Holders=1;t.Top=null;f.tokens[CA]=t;string engine=null;
    f.ViewBook(W,()=>engine=f.Reject(t));var r1=row();Check(r1.Class.Key=="contradicao"&&r1.Reason==engine&&engine.StartsWith("Distribuicao insuficiente",StringComparison.Ordinal)&&r1.Gate==r1.Class,"primeira regra do motor preservada: "+engine);Check(r1.First.Contains("Top EOA")&&r1.Deciding!=null&&r1.Why.Contains("criador com 100%")&&r1.Why!=r1.First,"texto da primeira regra e da classe: "+r1.First+" / "+r1.Why);
    t.Dev=2;t.Holders=900;r1=row();Check(r1.Class.Key=="distribuicao"&&r1.Deciding==null&&r1.Why=="A primeira regra","sem outra regra a primeira define a classe");
    var random=new Random(31);f.tokens.Clear();for(int i=0;i<3000;i++){var x=Random521(random,i);f.tokens[x.Address]=x;}
    var all=f.BuildFunnel(W);foreach(var x in all.Rows)if(x.Reason!=null){Check(x.Known[0].Text==x.Reason&&x.First==x.Known[0].Shown,"primeira regra igual a do motor");Check(FunnelClass.Of((x.Deciding??x.Known[0]).Text,x.Token)==x.Class.Key||x.Deciding!=null&&x.Class.Key=="seguranca","a regra mostrada explica a classe "+x.Class.Key+": "+x.Why);}
    Check(all.Tradable==f.tokens.Values.Count(x=>DataTrace.Untradable(x)==null)&&all.Tradable<all.Rows.Count(x=>x.Class.Group!=FunnelGroup.Research),"negociaveis seguem o criterio documentado: "+all.Tradable);
    // A position in a pool that lost its liquidity: held, but neither tradable nor approved.
    f.tokens.Clear();var p=f.Hold(W);var gone=Safe(Quote(PoolA,1));gone.Liquidity=0;f.tokens[CA]=gone;all=f.BuildFunnel(W);r1=all.Rows.Single();Check(r1.Class.Key=="posicao"&&r1.Class.Group==FunnelGroup.Ongoing&&all.Tradable==0&&r1.Gate.Key=="pool","posicao com liquidez zero: "+r1.Gate.Key);
    var log=new StabilityLog("E");log.Beat(DateTime.UtcNow);log.Funnel(all);var hour=log.Data.Hours.Last();Check(StabilityLog.Passed(hour,0)==0&&(int)log.Values(hour,new Trade[0])[16]==0&&(int)log.Values(hour,new Trade[0])[35]==1,"posicao nao conta como aprovada nas etapas");
    f.tokens[CA]=Safe(Quote(PoolA,1));all=f.BuildFunnel(W);Check(all.Tradable==1&&all.Count(FunnelGroup.Approved)==0,"posicao saudavel e negociavel, mas nao e aprovacao deste ciclo");
    // The picture of the end of the cycle does not move with the live data.
    f.books[W].Positions.Clear();f.tokens.Clear();var live=Safe(Quote(PoolA,1));live.Liquidity=100;f.tokens[CA]=live;f.completedCycles=9;f.LogFunnel();f.Go("Agente",1);f.RenderCycleFunnel(true);Check(f.shownFunnel.Rows[0].Class.Key=="liquidez"&&f.funnelNote.Text.Contains("Fechamento do ciclo 9"),"tela mostra o fechamento: "+f.funnelNote.Text);
    live.Liquidity=40000;live.Mint=1;f.RenderCycleFunnel(true);Check(f.shownFunnel.Rows[0].Class.Key=="liquidez"&&f.shownFunnel.Rows[0].Token.Liquidity==100,"fotografia nao muda");f.funnelMoment.SelectedIndex=1;Check(f.shownFunnel.Rows[0].Class.Key=="seguranca"&&f.funnelNote.Text.StartsWith("Ao vivo",StringComparison.Ordinal),"ao vivo identificado: "+f.funnelNote.Text);f.closing=true;
   }Directory.Delete(data,true);
  }
 }
}
