// Regressao da build 521. Os numeros reais da auditoria aparecem so como formulas; nenhum registro do computador do usuario foi copiado para ca.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 public partial class MainForm {
  static bool Same(double a,double b,double tolerance=1e-9){return Math.Abs(a-b)<=tolerance*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));}
  static Dictionary<string,Action> Build521(FakeNet net){return new Dictionary<string,Action>{{"521 dados contraditorios",()=>Evidence521(net)},{"521 funil",Funnel521},{"521 holders",()=>Holders521(net)},{"521 fontes",()=>Sources521(net)},{"521 custos",Costs521},{"521 configuracao",Config521},{"521 compactacao",Archive521},{"521 estabilidade",()=>Stability521(net)},{"521 carteiras e shadow",()=>Wallets521(net)},{"521 tabelas",Tables521}};}

  static void Evidence521(FakeNet net){
   // The case of the audit: 100% of the supply with the creator, one holder, a pool being traded, and the chain saying 0%.
   var t=Safe(Quote(PoolA,1));t.Dev=100;t.Holders=1;t.Top=null;Check(DataTrace.CreatorContradiction(t),"creator 100% com pool negociado e contradicao");Check(Blockers.Contract(t,45,10).Count>0,"a protecao continua");
   t.HolderVerified=new HolderProof{Address=CA,Pair=PoolA,Dex=Dex,CreatorAddress=t.Creator,State="Verificado",Seen=DateTime.UtcNow,Top=5.7,CreatorBalance=0,Block="0x10"};
   Check(DataTrace.Contradictions(t).Any(c=>c.Key=="creator")&&DataTrace.Pairs(t).Any(p=>p.Fact=="Saldo do criador"&&p.Agree==false),"creator 100% contra 0% no RPC aparece como divergencia");
   using(var f=Open(NewFolder()))foreach(var name in ProfileNames.Concat(new[]{W}))f.ViewBook(name,()=>Check(f.Reject(t)!=null,"creator 100% nunca e aprovado em "+name));
   var field=DataTrace.Fields(t).First(x=>x.Key=="criador");Check(field.State==EvidenceState.Divergent&&!field.Valid&&field.Has,"o campo fica divergente, nao verificado");
   // Zero, missing and invalid are three different things.
   t=Safe(Quote(PoolA,1));t.Dev=0;Check(DataTrace.Fields(t).First(x=>x.Key=="criador").State!=EvidenceState.Unavailable,"zero e um valor");t.Dev=null;Check(DataTrace.Fields(t).First(x=>x.Key=="criador").State==EvidenceState.Unavailable,"ausente nao e zero");t.Dev=-3;Check(DataTrace.Fields(t).First(x=>x.Key=="criador").State==EvidenceState.Invalid,"fora de 0 a 100 e invalido");
   // Pool without liquidity and without market cap: the build 520 said 100% of coverage.
   t=Safe(Quote(PoolA,1));t.Liquidity=0;t.MC=null;var ind=DataTrace.Indicators(t,new List<Blocker>());Check(ind.Length==7&&ind[0].Percent<100,"cobertura nao chega a 100% sem market cap");Check(ind[1].Percent<100,"preco sem liquidez nao e dado valido");Check(ind[5].Mood==Mood.Bad,"pool sem liquidez nao e negociavel");Check(DataTrace.Untradable(t)!=null,"motivo de nao negociar");
   t=Safe(Quote(PoolA,1));t.Seen=DateTime.UtcNow.AddMinutes(-5);Check(DataTrace.Untradable(t)!=null&&DataTrace.Fields(t).First(x=>x.Key=="preco").State==EvidenceState.Stale,"cotacao vencida aparece como antiga");
   // What GoPlus sent is kept as it came.
   net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});net.Creator="1.000000";net.HolderCount="1";var s=Quote(PoolA,1);PublicApi.Security(s);Check(s.Dev==100&&s.GoPlus!=null&&s.GoPlus.Get("creator_percent")=="1.000000"&&s.GoPlus.Get("holder_count")=="1","valor recebido e valor usado guardados: "+s.Dev);Check(s.GoPlus.Get("campo_inexistente")==null||s.GoPlus.Get("campo_inexistente").Length==0,"campo nao enviado fica marcado");net.Creator="0.01";net.HolderCount=null;net.Pools.Clear();
   var r=new Random(3);for(int i=0;i<4000;i++){t=Random521(r,i);var x=DataTrace.Indicators(t,Blockers.Contract(t,45,10));foreach(var k in x)Check(!k.Percent.HasValue||k.Percent>=0&&k.Percent<=100,"indicador entre 0 e 100");Check(x[4].Mood!=Mood.Good||TokenMetrics.ContractIssue(t).Length==0&&!DataTrace.CreatorContradiction(t),"sem falsa seguranca no token "+i+": "+x[4].Text+" / "+TokenMetrics.ContractIssue(t)+" / creator "+t.Dev+" holders "+t.Holders+" rpc "+(t.HolderVerified==null?"nao":t.HolderVerified.State+" "+t.HolderVerified.CreatorBalance));}
  }

  static void Funnel521(){
   string data=NewFolder();using(var f=Open(data)){
    var r=new Random(77);var wallets=ProfileNames.Concat(new[]{W,Manual_}).ToArray();int approved=0;
    f.InBook("Moderado",()=>{var t=Safe(Quote(PoolB,1));t.Address=t.Permission.Address=Other;f.tokens[Other]=t;f.TrackQuotes(new[]{t});Check(f.BuyCore(t,5,"preparo",null,"Momentum"),"posicao de preparo");});f.tokens.Clear();
    for(int i=0;i<9000;i++){var t=Random521(r,i);if(i<400)f.tokens[t.Address]=t;
     foreach(var name in wallets)f.ViewBook(name,()=>{
      if(name==Manual_)return;string market=f.MarketPrefilter(t),contract=f.SecurityGate(t),all=f.Reject(t);var known=f.KnownBlockers(t);if(all==null)approved++;
      Check((all==null)==(known.Count==0),"token "+i+" em "+name+": motor diz "+(all??"aprovado")+", lista tem "+known.Count+(known.Count>0?" ("+known[0].Text+")":""));
      if(all!=null)Check(known[0].Text==all,"token "+i+" em "+name+": primeiro bloqueio '"+known[0].Text+"', motor '"+all+"'");
      if(contract!=null)Check(known.Any(b=>b.Text==contract),"bloqueio do contrato listado: "+contract);
      var rules=Blockers.Contract(t,(double)f.agentTop.Value,(double)f.agentDev.Value);Check((contract==null)==(rules.Count==0)&&(contract==null||rules[0].Text==contract),"ordem do contrato: "+contract);
      Check(FunnelClass.Get(FunnelClass.Of(all,t))!=null,"classe conhecida");});}
    Check(approved>20,"a amostra tem aprovados: "+approved);
    foreach(var name in ProfileNames.Concat(new[]{W})){var x=f.BuildFunnel(name);Check(x.Total==f.tokens.Count&&FunnelClass.All.Sum(c=>x.Count(c.Key))==x.Total&&Enum.GetValues(typeof(FunnelGroup)).Cast<FunnelGroup>().Sum(g=>x.Count(g))==x.Total,"classes somam o total em "+name);Check(x.Rows.Select(k=>k.Token.Address).Distinct().Count()==x.Total,"nenhum token em duas classes");Check(x.Rows.All(k=>k.Class.Group==FunnelGroup.Approved||k.Known.Count>0&&k.Shown.Length>0),"todo token parado tem explicacao");Check(x.Rows.All(k=>(k.Reason==null)==(k.Class.Group==FunnelGroup.Approved)),"so aprovado fica entre os aprovados");}
    Check(FunnelClass.All.Select(c=>c.Key).Distinct().Count()==27,"27 classes distintas");
    // A token that waits for the holders but already failed on the creator is counted as a failure.
    f.tokens.Clear();var odd=Safe(Quote(PoolA,1));odd.Dev=100;odd.Holders=1;odd.Top=null;f.tokens[CA]=odd;Check(f.BuildFunnel(W).Rows[0].Class.Key=="contradicao","creator contraditorio nao fica como 'aguardando Top EOA'");odd.Dev=40;odd.Holders=900;Check(f.BuildFunnel(W).Rows[0].Class.Key=="concentracao","creator acima do limite conta como reprovado");odd.Dev=2;Check(f.BuildFunnel(W).Rows[0].Class.Key=="distribuicao","so o Top ausente continua pendente");
    odd.Mint=null;Check(f.BuildFunnel(W).Rows[0].Class.Key=="permissoes","permissao desconhecida");odd.Mint=0;odd.Top=20;odd.Permission=null;Check(f.BuildFunnel(W).Rows[0].Class.Key=="rpc","aguardando RPC");
    // Same ticker, different contracts: two tokens, two rows.
    var twin=Safe(Quote(PoolB,1));twin.Address=Other;twin.Symbol=odd.Symbol;f.tokens[Other]=twin;Check(f.BuildFunnel(W).Rows.Count==2,"mesmo ticker nao une contratos");f.closing=true;
   }Directory.Delete(data,true);
  }

  static void Holders521(FakeNet net){
   string data=NewFolder();using(var f=Open(data)){
    f.strategyMode.SelectedItem=W;Func<Token,HolderStage> stage=x=>{f.tokens[CA]=x;return f.HolderState(x).Stage;};var t=Safe(Quote(PoolA,1));t.Top=null;
    Check(stage(t)==HolderStage.Scheduled,"agendada: "+f.HolderState(t).Label);f.holderRunning=EvidenceKey(t);Check(stage(t)==HolderStage.Running,"em processamento");f.holderRunning=null;
    t.Volume=1;Check(stage(t)==HolderStage.Waived,"dispensada pelo mercado");t.Volume=20000;t.SecuritySeen=DateTime.MinValue;Check(stage(t)==HolderStage.WaitingAudit,"espera a auditoria base");t.SecuritySeen=DateTime.UtcNow;
    t.Mint=1;Check(stage(t)==HolderStage.Rejected||stage(t)==HolderStage.Waived,"contrato reprovado");t.Mint=0;t.SellTax=9;Check(stage(t)==HolderStage.Rejected,"imposto reprovado");t.SellTax=1;t.Dev=40;t.Holders=800;Check(stage(t)==HolderStage.Rejected&&!f.HolderCandidateReady(t),"creator acima do limite: motor e tela concordam");t.Dev=100;t.Holders=1;Check(stage(t)==HolderStage.Contradictory&&!f.HolderCandidateReady(t),"creator 100%: dados contraditorios, sem consulta inutil");t.Dev=1;t.Holders=300;
    t.Creator=null;Check(stage(t)==HolderStage.Insufficient,"sem endereco do criador");t.Creator="0x"+new string('3',40);t.HolderVerified=new HolderProof{State="ND / divergencia",Issue="Timeout",Seen=DateTime.UtcNow};Check(stage(t)==HolderStage.Unavailable,"indisponivel depois de falha");t.HolderVerified.Issue="Saldo divergente entre nos";Check(stage(t)==HolderStage.Contradictory,"nos divergentes");
    t.HolderVerified=new HolderProof{Address=CA,Pair=PoolA,Dex=Dex,CreatorAddress=t.Creator,State="Verificado",Seen=DateTime.UtcNow,Top=20,CreatorBalance=1,Block="0x10"};Check(stage(t)==HolderStage.Done,"concluida");
    // The states never promise a reading that the queue would not make.
    var r=new Random(12);for(int i=0;i<3000;i++){var x=Random521(r,i);x.HolderVerified=null;f.tokens.Clear();f.tokens[x.Address]=x;var s=f.HolderState(x).Stage;if(s==HolderStage.Scheduled)Check(f.HolderCandidateReady(x),"agendada so quando a fila aceita, token "+i);if(f.HolderCandidateReady(x)&&f.AnyProfileMarket(x))Check(s==HolderStage.Scheduled||s==HolderStage.WaitingLimit||s==HolderStage.Contradictory||s==HolderStage.WaitingAudit||s==HolderStage.Rejected||s==HolderStage.Insufficient,"fila "+s+" no token "+i);}
    f.closing=true;}Directory.Delete(data,true);
  }

  static void Sources521(FakeNet net){
   Func<string,ApiOutcome> of=code=>DiagnosticsLog.Outcome(code,false,false);Check(of("HTTP OK / JSON")==ApiOutcome.Usable&&of("HTTP OK / conteudo insuficiente: sem candles")==ApiOutcome.Insufficient&&of("RPC parcial")==ApiOutcome.Partial&&of("RPC OK / campo opcional ausente")==ApiOutcome.Usable&&of("RPC OK / sem eventos")==ApiOutcome.Usable,"classes de resposta");
   Check(DiagnosticsLog.Outcome("HTTP 503",true,false)==ApiOutcome.HttpError&&DiagnosticsLog.Outcome("Timeout",true,false)==ApiOutcome.Timeout&&DiagnosticsLog.Outcome("ConnectFailure",true,false)==ApiOutcome.NoAnswer&&DiagnosticsLog.Outcome("HTTP OK / vazio",false,true)==ApiOutcome.Empty&&DiagnosticsLog.Outcome("Cache valido",false,false)==ApiOutcome.Cache,"classes de falha");
   var h=new ApiHealthRow();for(int i=1;i<=1000;i++)h.Take(ApiOutcome.Usable,i,10,DateTime.UtcNow);h.Take(ApiOutcome.Partial,5,1,DateTime.UtcNow);h.Take(ApiOutcome.Cache,0,0,DateTime.UtcNow);h.Take(ApiOutcome.Timeout,9000,0,DateTime.UtcNow);var sum=SourceHealth.Of("x",new[]{h});Check(sum.Sent==1002&&sum.Answered==1001&&sum.Usable==1000&&sum.Cached==1&&h.Samples.Count==512,"cache nao conta como consulta e a amostra tem limite");Check(SourceHealth.Percentile(new float[]{10,20,30,40},.5)==25&&SourceHealth.Percentile(new float[]{7},.95)==7&&SourceHealth.Percentile(new float[0],.5)==null,"mediana e P95");
   // HTTP 200 with nothing useful inside, from each provider.
   var js=new JavaScriptSerializer();Func<string,string,string> lack=(url,body)=>PublicApi.Lack(new Uri(url),js.DeserializeObject(body));
   Check(lack("https://api.gopluslabs.io/api/v1/token_security/56?contract_addresses="+CA,"{\"code\":1,\"result\":{\""+CA+"\":{}}}")!=null&&lack("https://api.gopluslabs.io/x","{\"code\":4029,\"message\":\"limit\"}")!=null&&lack("https://api.gopluslabs.io/x","{\"code\":1,\"result\":{\""+CA+"\":{\"is_honeypot\":\"0\"}}}")==null,"GoPlus 200 sem conteudo");
   Check(lack("https://api.geckoterminal.com/api/v2/networks/bsc/pools/x/ohlcv/minute","{\"data\":{\"attributes\":{\"ohlcv_list\":[]}}}")!=null&&lack("https://api.dexscreener.com/latest/dex/tokens/x","{\"pairs\":[]}")=="vazio"&&lack("https://api.honeypot.is/v2/IsHoneypot","{\"simulationSuccess\":false}")!=null&&lack("https://api.honeypot.is/v1/TopHolders","{\"holders\":[]}")!=null,"demais fontes 200 sem conteudo");
   Action clear=()=>{net.Down.Clear();net.Garbage.Clear();net.Broken.Clear();net.Limited.Clear();PublicApi.ResetLimits();};net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});
   net.NoAnalysis=true;var t=Quote(PoolA,1);PublicApi.Security(t);Check(PaperProfile.KnownGate(t)!=null&&!t.Honey.HasValue,"GoPlus 200 vazio nao aprova o contrato");net.NoAnalysis=false;Check(DiagnosticsLog.ApiRows().Any(x=>x.Provider.Contains("goplus")&&x.Insufficient>0),"e fica registrado como conteudo insuficiente");
   // Partial RPC, nodes behind and second source out: never approval.
   net.Reserve=null;clear();t=Safe(Quote(PoolA,1));t.Permission=null;PublicApi.AuditPermissions(t);Check(PaperProfile.RpcWait(t)!=null,"RPC sem resposta mantem a espera");net.Reserve=1e18;clear();PublicApi.AuditPermissions(t);Check(t.Permission!=null&&PaperProfile.RpcWait(t)==null,"RPC com campo opcional ausente continua util: "+(t.Permission==null?"":t.Permission.Issue));Check(DiagnosticsLog.ApiRows().Any(x=>x.OptionalGaps>0),"campo opcional ausente registrado a parte");
   t.ConfirmedPrice=null;Check(MultiEvidence.QuoteGate(t)!=null,"sem segunda fonte nao ha compra");net.ResetChain();net.Pools.Clear();clear();
   string data=NewFolder();using(var f=Open(data)){t=Safe(Quote(PoolA,1));t.SecuritySeen=DateTime.UtcNow.AddMinutes(-9);f.tokens[CA]=t;Check(f.StaleBySource()["GoPlus"]==1&&f.StaleBySource()["DEX Screener"]==0,"leituras vencidas por fonte");f.closing=true;}Directory.Delete(data,true);
  }

  static void Costs521(){
   var r=new Random(9);for(int i=0;i<20000;i++){double a=r.NextDouble()*100,gas=r.NextDouble()*.4,fee=r.NextDouble()*2,slip=r.NextDouble()*4;double? tax=r.Next(15)==0?(double?)null:r.NextDouble()*20,liq=Math.Pow(10,2.5+r.NextDouble()*3);bool blocked=r.Next(20)==0;
    var b=CostSheet.Buy(a,gas,fee,slip,tax,liq);var s=CostSheet.Sell(a,gas,fee,slip,tax,liq,blocked);Check(Same(b.Net,PaperMath.Buy(a,gas,fee,slip,tax,liq))&&Same(s.Net,PaperMath.Sell(a,gas,fee,slip,tax,liq,blocked)),"valor liquido igual ao do motor");Check(Same(b.Gross-b.Total(),b.Net)&&Same(s.Gross-s.Total(),s.Net),"componentes fecham com o total");
    if(tax.HasValue&&a>5&&!blocked){double net=PaperMath.Buy(a,gas,fee,slip,tax,liq);var even=CostSheet.BreakEven(a,net,gas,fee,slip,tax,liq);if(even.HasValue)Check(Same(PaperMath.Sell(net*(1+even.Value/100),gas,fee,slip,tax,liq,false),a,1e-6),"alta para empatar devolve o valor");}}
   Check(CostSheet.BreakEven(5,4.7,.06,.8,1,null,10000)==null&&CostSheet.BreakEven(5,4.7,.06,.8,1,1,0)==null,"sem dado nao ha estimativa de empate");
   // Whole life of a position: entry, partial, exit. The result is the price effect minus the costs, to the last cent.
   string data=NewFolder();using(var f=Open(data)){
    var p=f.Hold(W);Check(p.EntryCosts!=null&&f.books[W].History[0].Costs!=null&&f.books[W].History[0].FillPrice==1,"compra guarda os custos");var t=Safe(Quote(PoolA,1.3));f.tokens[CA]=t;f.TrackQuotes(new[]{t});f.ManageExitsOf(W);var open=f.CostsOfIn(W,p);Check(open.NetPnl.HasValue&&open.Total>0&&Same(open.GrossPnl.Value-open.Total.Value,open.NetPnl.Value),"posicao aberta fecha a conta");
    f.InBook(W,()=>f.SellCore(p,t,.5,"parcial",true));using(var g=Open(data)){var q=g.books[W].Positions[0];Check(q.EntryCosts!=null&&q.ExitCosts!=null&&Same(q.EntryCosts.Total(),p.EntryCosts.Total())&&q.BestNet==p.BestNet,"reinicio com posicao aberta preserva os custos");g.closing=true;}
    f.InBook(W,()=>f.SellCore(p,t,1,"fim",true));var x=f.LastSale(W);var c=f.CostsOfIn(W,x);Check(x.OutcomePnl.HasValue&&x.EntryCosts!=null&&x.ExitCosts!=null&&Same(x.ExitCosts.Gross+p.EntryCosts.Net-p.EntryCosts.Net,p.EntryCosts.Net*1.3,1e-6),"venda parcial e final somadas");Check(Same(c.GrossPnl.Value,x.ExitCosts.Gross-p.EntryCosts.Net,1e-6)&&Same(c.GrossPnl.Value-c.Total.Value,c.NetPnl.Value),"encerrada: bruto menos custo = liquido");
    // Trades of the earlier builds have no record: unknown, never zero.
    var old=new Trade{Side="Venda virtual",Address=Other,Symbol="OLD",Amount=4,Pnl=-1,OutcomePnl=-1,Time=DateTime.Now};f.books[W].History.Add(old);c=f.CostsOfIn(W,old);Check(!c.Total.HasValue&&!c.GrossPnl.HasValue&&c.NetPnl==-1&&CostRows(c).Count==0,"operacao antiga sem custos fica desconhecida");f.closing=true;
   }Directory.Delete(data,true);
  }
  void ManageExitsOf(string wallet){InBook(wallet,()=>{foreach(var p in book.Positions){var t=PositionQuote(p);Observe(p,(NetSell(p,t,1)/p.Cost-1)*100,(t.Price/p.EntryPrice-1)*100);}});}
  TradeCosts CostsOfIn(string wallet,object item){TradeCosts c=null;ViewBook(wallet,()=>c=item is Trade?CostsOf((Trade)item):CostsOf((Position)item));return c;}

  static void Config521(){
   string data=NewFolder(),logs=Path.Combine(data,"logs"),old=null;DiagnosticsLog.Init(logs);
   using(var f=Open(data)){
    string json=f.js.Serialize(f.Configuration());Check(json.Length>1500,"a configuracao passa do limite antigo: "+json.Length);f.lastConfig=null;f.CaptureConfiguration();
    // More than 5000 characters, with commas, quotes and line breaks.
    var big=f.js.Deserialize<Dictionary<string,object>>(json);big["extra"]=string.Join(",",Enumerable.Range(0,900).Select(i=>"\"campo\n"+i+"\""));string large=f.js.Serialize(big);Check(large.Length>5000,"configuracao grande");DiagnosticsLog.Write("configuration_changes",ConfigRecord.Header,ConfigRecord.Cells(f.ReplayKey(),large));DiagnosticsLog.Close();
    var rows=CsvFile.Rows(new StringReader(File.ReadAllText(Path.Combine(logs,DiagnosticsLog.Session,"configuration_changes.csv")).TrimStart('\uFEFF'))).ToArray();int key=Array.IndexOf(rows[0],"config_key"),cell=Array.IndexOf(rows[0],"config_json"),hash=Array.IndexOf(rows[0],"sha256");Check(rows.Length==3&&rows.All(x=>x.Length==rows[0].Length),"uma linha por configuracao");Check(rows[2][cell]==large&&ConfigRecord.State(rows[2][cell],rows[2][hash])=="valida","JSON com mais de 5000 caracteres volta identico");
    // The session can be rebuilt: the numbers of the record give the same engine key.
    var saved=ConfigRecord.Read(rows[1][cell]);Check(Convert.ToString(saved["key"])==f.ReplayKey()&&rows[1][key].StartsWith(f.ReplayKey(),StringComparison.Ordinal),"configuracao gravada reconstroi a sessao");Check(Convert.ToDecimal(saved["amount"])==f.amount.Value&&Convert.ToDecimal(saved["stop_percent"])==f.autoSL.Value,"valores iguais aos do motor");old=json;f.closing=true;
   }
   Check(ConfigRecord.State(old.Substring(0,1500))=="cortada"&&ConfigRecord.State("{quebrado")=="ilegivel"&&ConfigRecord.State(old,"00")=="alterada","historico corrompido identificado");
   // Secrets.
   string token="Bearer abcdefghijklmnop1234567890";Check(!Secrets.Clean("erro "+token).Contains("abcdefghijklmnop"),"Bearer removido");foreach(var x in new[]{"{\"api_key\":\"s3gr3d0-valor\",\"ok\":1}","password=minhasenha123","https://user:segredo99@host/x","\"private_key\": \"0xabc123\"","sk-abcdefghijklmnopqrstuvwx"}){string c=Secrets.Clean(x);Check(Secrets.Found(x)&&!c.Contains("s3gr3d0")&&!c.Contains("minhasenha")&&!c.Contains("segredo99")&&!c.Contains("0xabc123")&&!c.Contains("sk-abcdef"),"segredo removido: "+c);Check(Secrets.Clean(c)==c,"limpeza repetida nao muda");}
   Check(!Secrets.Found(old)&&!Secrets.Found("Token 0x"+new string('a',40)+" com liquidez")&&!Secrets.Found("chave V7.3|profiles-v2|5,10"),"texto comum nao e confundido com segredo");ConfigRecord.Read(Secrets.Clean("{\"version\":\"V\",\"key\":\"k\",\"api_key\":\"abc\"}"));
   Environment.SetEnvironmentVariable("BNB_X_BEARER","valor-local-de-teste");Check(!Secrets.Clean("falha com valor-local-de-teste").Contains("valor-local"),"chave local removida");Environment.SetEnvironmentVariable("BNB_X_BEARER",null);
   // Formulas.
   foreach(var x in new[]{"=1+1","+cmd","-2+3","@SUM(A1)","\t=1","  =1","\r=1","\uFEFF=1"}){Check(DiagnosticsLog.Formula(x),"formula reconhecida");string c=DiagnosticsLog.Cell(x);Check(CsvFile.Rows(new StringReader(c)).First()[0].StartsWith("'",StringComparison.Ordinal),"formula neutralizada");Check(Csv(x).StartsWith("\"'",StringComparison.Ordinal),"formula neutralizada na exportacao");}Check(DiagnosticsLog.Cell(-2.5)=="-2.5"||DiagnosticsLog.Cell(-2.5)=="\"-2.5\"","numero negativo continua numero");
   string cut=CsvFile.Rows(new StringReader(DiagnosticsLog.Cell(new string('x',9000)))).First()[0];Check(cut.Contains("cortado")&&cut.Length<4100,"corte avisa o tamanho");Check(CsvFile.Rows(new StringReader(DiagnosticsLog.Cell(new FullText(new string('x',9000))))).First()[0].Length==9000,"texto integral nao e cortado");
   // The check made before the export.
   string stage=NewFolder(),session=Path.Combine(stage,"sessoes","20990101-000000-atual"),before=Path.Combine(stage,"sessoes","20200101-000000-antiga");Directory.CreateDirectory(session);Directory.CreateDirectory(before);
   File.WriteAllText(Path.Combine(stage,"ok.json"),"{\"a\":1}");File.WriteAllText(Path.Combine(session,"a.csv"),"x,y\r\n1,\"a,b\"\r\n");File.WriteAllText(Path.Combine(before,"configuration_changes.csv"),"config_key,config_json\r\nk,\""+old.Substring(0,1500).Replace("\"","\"\"")+"\"\r\n");
   var ok=IntegrityReport.Check(stage,"20990101-000000-atual");Check(ok.Ok&&ok.ConfigsCut==1&&ok.History.Count==1,"defeito antigo e informado sem reprovar: "+ok.Text());
   File.WriteAllText(Path.Combine(stage,"ruim.json"),"{quebrado");File.WriteAllText(Path.Combine(session,"b.csv"),"x,y\r\n1\r\n=1+1,2\r\n"+token+",3\r\n");var bad=IntegrityReport.Check(stage,"20990101-000000-atual");Check(!bad.Ok&&bad.Problems.Count==4&&!bad.Text().Contains("abcdefghijklmnop"),"JSON quebrado, colunas, formula e credencial: "+bad.Text());
   // The ZIP opens in any system: standard separator.
   string zip=Path.Combine(data,"x.zip");DiagnosticZip.Create(stage,zip);using(var z=File.OpenRead(zip)){var b=new byte[z.Length];z.Read(b,0,b.Length);string raw=Encoding.ASCII.GetString(b);Check(raw.Contains("sessoes/20990101-000000-atual/a.csv")&&!raw.Contains("sessoes\\"),"separador padrao no ZIP");}
   Directory.Delete(stage,true);Directory.Delete(data,true);
  }

  static void Archive521(){
   string data=NewFolder(),root=Path.Combine(data,"logs");DiagnosticsLog.Init(root);string past=Path.Combine(root,"20200101-000000-antiga");Directory.CreateDirectory(past);var random=new Random(5);string body="a,b\r\n"+string.Concat(Enumerable.Range(0,20000).Select(i=>i+",linha repetida "+random.Next(50)+"\r\n"));string file=Path.Combine(past,"decisions.csv");File.WriteAllText(file,body);
   string busy=Path.Combine(past,"api_health.csv");File.WriteAllText(busy,body);DiagnosticsLog.PartLimit=65536;for(int i=0;i<3000;i++)DiagnosticsLog.Write("teste","n,texto",i,new string('y',60));DiagnosticsLog.Flush();string mine=Path.Combine(root,DiagnosticsLog.Session);int parts=Directory.GetFiles(mine,"teste*.csv").Length;Check(parts>2,"partes menores: "+parts);
   using(var open=new FileStream(busy,FileMode.Open,FileAccess.Write,FileShare.ReadWrite))LogArchive.PackClosed(()=>false);
   Check(!File.Exists(file)&&File.Exists(file+".gz")&&new FileInfo(file+".gz").Length<body.Length/4,"arquivo fechado compactado");if(Environment.OSVersion.Platform==PlatformID.Win32NT)Check(File.Exists(busy)&&!File.Exists(busy+".gz"),"arquivo em uso fica como estava");
   DiagnosticsLog.Write("teste","n,texto",9999,"depois");DiagnosticsLog.Flush();string copy=Path.Combine(data,"copia");DiagnosticsLog.Snapshot(copy);Check(File.ReadAllText(Path.Combine(copy,"20200101-000000-antiga","decisions.csv"))==body&&File.ReadAllText(Path.Combine(copy,"20200101-000000-antiga","api_health.csv"))==body,"a exportacao devolve o conteudo identico");
   var numbers=Directory.GetFiles(Path.Combine(copy,DiagnosticsLog.Session),"teste*.csv").SelectMany(x=>File.ReadAllLines(x).Skip(1)).Select(x=>CsvFile.Rows(new StringReader(x)).First()).Select(x=>int.Parse(x[x.Length-2])).OrderBy(x=>x).ToArray();Check(numbers.Length==3001&&numbers.Distinct().Count()==3001,"nenhuma linha perdida ou repetida: "+numbers.Length);
   // A damaged or interrupted copy never replaces the original.
   File.WriteAllText(file,body);File.WriteAllText(file+".gz","lixo");int left=LogArchive.PackClosed(()=>false);Check(File.Exists(file)&&File.ReadAllText(file)==body,"copia diferente nao apaga o original: "+left);
   DiagnosticsLog.PartLimit=8388608;DiagnosticsLog.Close();Directory.Delete(data,true);
  }

  static void Stability521(FakeNet net){
   var t0=new DateTime(2026,1,5,10,0,0,DateTimeKind.Utc);var s=new StabilityLog("521");for(int i=0;i<=120*71;i++)s.Beat(t0.AddSeconds(30*i));Check(!s.Complete&&Same(s.Streak.TotalHours,71),"71 horas nao bastam");for(int i=0;i<=120;i++)s.Beat(t0.AddHours(71).AddSeconds(30*i));Check(s.Complete&&s.Data.Hours.Count==73&&Same(s.Data.Hours[3].UpSeconds,3600),"72 horas seguidas concluem");Check(s.Verdict.Contains("concluído"),"veredito");
   s=new StabilityLog("521");for(int i=0;i<=120*40;i++)s.Beat(t0.AddSeconds(30*i));s.Beat(t0.AddHours(41));for(int i=1;i<=120*40;i++)s.Beat(t0.AddHours(41).AddSeconds(30*i));Check(!s.Complete&&s.Data.Hours.Sum(h=>h.Interruptions)==1&&Same(s.Best.TotalHours,40),"uma hora sem registro quebra as 72 horas");
   var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};var again=new StabilityLog("522");again.Data=js.Deserialize<StabilityData>(js.Serialize(s.Data));again.Beat(t0.AddHours(81).AddMinutes(1));Check(again.Data.Hours.Sum(h=>h.Restarts)==1&&again.Streak==TimeSpan.Zero&&Same(again.Best.TotalHours,40,1e-6)&&again.Data.Hours.Last().Builds.Contains("522"),"reinicio e troca de versao recomecam o trecho e ficam registrados");
   var row=again.Values(again.Data.Hours[0],new Trade[0]);Check(row.Length==StabilityLog.Header.Split(',').Length,"colunas do relatorio por hora");Check(again.Report(new Trade[0]).Contains("ainda não concluído"),"relatorio consolidado nao declara o teste sem evidencia");
   var many=new StabilityLog("521");for(int i=0;i<400;i++)many.At(t0.AddHours(i));Check(many.Data.Hours.Count==StabilityLog.Keep,"registro tem limite");
   // Cycle postponed by a manual audit starts when it ends; saved report survives a broken file.
   string data=NewFolder();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});using(var f=Open(data)){
    f.autoScan.Checked=true;f.busy=true;f.scanRunning=false;Wait(f.ScanTick());Check(f.retryScan&&f.missedCycles==1&&f.completedCycles==0,"inicio adiado pela auditoria manual");f.busy=false;Wait(f.RetryScan());Check(!f.retryScan&&f.completedCycles==1,"ciclo roda logo depois");
    f.busy=true;f.scanRunning=true;Wait(f.ScanTick());Check(!f.retryScan&&f.missedCycles==2,"ciclo em andamento nao gera repeticao");f.busy=f.scanRunning=false;f.previousCycle=DateTime.UtcNow.AddSeconds(-61);f.CycleStart();Check(f.delayedCycles==1&&f.cycleGap>60,"ciclo atrasado contado");
    f.autoScan.Checked=false;f.retryScan=true;Wait(f.RetryScan());Check(f.completedCycles==1,"scanner pausado nao recomeca sozinho");
    net.Down.Add("*");PublicApi.ResetLimits();f.autoScan.Checked=true;Wait(f.Scan());Check(f.scanFailed&&f.stability.Data.Hours.Sum(h=>h.Failed)==1,"internet fora: ciclo falho registrado");net.Down.Clear();PublicApi.ResetLimits();Wait(f.Scan());Check(!f.scanFailed,"internet de volta: ciclo seguinte funciona");
    f.HealthHeartbeat("teste");f.SaveStability();Check(File.Exists(f.StabilityPath()),"registro gravado");f.closing=true;}
   using(var f=Open(data)){Check(f.stability.Data.Hours.Sum(h=>h.Cycles)>=2,"registro lido depois do reinicio");f.closing=true;}File.WriteAllText(Path.Combine(data,"estabilidade-v1.json"),"{quebrado");foreach(var x in Directory.GetFiles(data,"estabilidade-v1.json.*"))File.Delete(x);using(var f=Open(data)){Check(!f.storageFault,"registro ilegivel nao bloqueia o agente");f.closing=true;}
   net.Pools.Clear();Directory.Delete(data,true);
  }

  static void Wallets521(FakeNet net){
   string data=NewFolder();using(var f=Open(data)){
    f.strategyMode.SelectedItem=W;f.portfolioView.SelectedItem=W;var p=f.Hold(W);var t=Safe(Quote(PoolA,.5));f.tokens[CA]=f.selected=t;f.TrackQuotes(new[]{t});f.InBook(W,()=>f.SellCore(p,t,1,"stop",true));
    f.OpenTicket();Check(Convert.ToString(f.portfolioView.SelectedItem)==Manual_&&f.WalletRole(Manual_)=="Ordens manuais"&&f.WalletRole(W)=="Agente agora","uso de cada carteira");f.lastBar=DateTime.MinValue;f.UpdateLiveUi();Check(f.shell.AgentWallet==Names.Label(W)&&f.shell.AgentToday<0&&f.shell.Day==0&&f.shell.Wallet==Manual_,"cabecalho separa a carteira exibida da carteira do agente");
    f.Go("Pulse");Check(Convert.ToString(f.portfolioView.SelectedItem)==W,"sair da ordem manual devolve a carteira anterior");f.portfolioView.SelectedItem="Moderado";f.OpenTicket();f.portfolioPages.Index=0;Check(Convert.ToString(f.portfolioView.SelectedItem)=="Moderado","trocar de secao tambem devolve");
    var rows=f.ResultRows(f.books[W]);Func<string,GridRow> row=n=>rows.First(x=>(string)x.Cells[1]==n);Check((int)row("Nesta sessão").Cells[3]==1&&(string)row("Hoje").Cells[5]==(string)row("Todo o histórico").Cells[5]&&rows.Any(x=>(string)x.Cells[0]=="Versão do motor")&&rows.Any(x=>(string)x.Cells[0]=="Estratégia"),"resultados por periodo, versao e estrategia");
    f.books[W].History[0].Time=f.books[W].History[1].Time=DateTime.Now.AddDays(-3);rows=f.ResultRows(f.books[W]);Check((int)row("Nesta sessão").Cells[3]==0&&(int)row("Hoje").Cells[3]==0&&(int)row("Todo o histórico").Cells[3]==1,"historico separado de hoje e da sessao");f.books[W].History[0].Time=f.books[W].History[1].Time=DateTime.Now;f.SaveAll();f.closing=true;}
   // Three losses, then a restart: the limit is still in force. A new build number does not change it either.
   using(var f=Open(data)){var losses=f.books[W];for(int i=0;i<2;i++){var ca="0x"+new string((char)('5'+i),40);losses.History.Add(new Trade{Side="Compra virtual",Address=ca,Symbol="L"+i,Amount=5,Time=DateTime.Now,Engine="V7.3"});losses.History.Add(new Trade{Side="Venda virtual",Address=ca,Symbol="L"+i,Amount=4.5,Pnl=-.5,OutcomePnl=-.5,Time=DateTime.Now,Engine="V7.3"});losses.Cash-=.5;}Check(BookIssue(losses,300)==null,"livro de preparo");f.book=losses;f.SaveBook();f.closing=true;}
   using(var f=Open(data)){string stop=null;f.ViewBook(W,()=>stop=f.RiskStop());Check(stop!=null,"reinicio depois de tres perdas mantem o bloqueio");Check(File.ReadAllText(f.BookPath(W)).IndexOf("\"521\"",StringComparison.Ordinal)<0,"a carteira nao guarda o numero da build");f.closing=true;}
   Directory.Delete(data,true);
   // Shadow: attempts repeat, contracts do not.
   data=NewFolder();using(var f=Open(data)){f.ViewBook(W,()=>{for(int round=0;round<3;round++)for(int i=0;i<70;i++){var t=Safe(Quote(PoolA,1));t.Address="0x"+i.ToString("x").PadLeft(40,'0');t.Pair="0x"+(i+500).ToString("x").PadLeft(40,'0');t.Opportunity.ToString();f.TryShadow(W,t,"Liquidez abaixo de 10000");}});
    Check(f.shadows.Count==48&&f.shadowStarted==48,"vagas do estudo iguais as da build 520: "+f.shadows.Count);Check(f.shadowSkipped==66&&f.shadowRefused.Count==22,"66 tentativas sao 22 contratos: "+f.shadowSkipped+" e "+f.shadowRefused.Count);f.SaveShadows();f.closing=true;}
   using(var f=Open(data)){Check(f.shadowInherited==48&&f.shadowStarted==0,"herdadas de outra sessao: "+f.shadowInherited);f.closing=true;}Directory.Delete(data,true);
  }

  static void Tables521(){
   foreach(var x in new Dictionary<string,double?>{{"$1.2M",1.2e6},{"-$3.40",-3.4},{"+$0.05",.05},{"+12.5%",12.5},{"$1,234.50",1234.5},{"há 5s",5},{"há 3 min",180},{"há 2h",7200},{"15m",900},{"3 de 7",3},{"182 ms",182},{"Momentum",null},{"0x12ab",null},{"$0.0₄4436",.00004436}}){var n=Grid.Number(x.Key);Check(n.HasValue==x.Value.HasValue&&(!n.HasValue||Same(n.Value,x.Value.Value,1e-9)),"leitura de "+x.Key+": "+n);}
   using(var g=new Grid("Nome","Valor","Data")){g.CreateControl();Func<string,string,double,GridRow> r=(n,v,d)=>new GridRow(n,n,v,"x").Key(2,d);var rows=new[]{r("b","$2.5K",3),r("a","ND",1),r("d","-$10",2),r("c","$900",4)};g.Sync(rows);Func<string> order=()=>string.Concat(g.Rows.Cast<System.Windows.Forms.DataGridViewRow>().Select(x=>(string)x.Tag));
    Check(order()=="badc","ordem original");g.SortBy(1);Check(order()=="bcda","maior primeiro, desconhecido no fim: "+order());g.SortBy(1);Check(order()=="dcba","menor primeiro, desconhecido no fim: "+order());g.SortBy(1);Check(order()=="badc","terceiro clique volta a ordem original");g.SortBy(2);Check(order()=="cbda","data pela chave");g.Sync(rows.Reverse().ToArray());Check(order()=="cbda","atualizacao mantem a ordem escolhida");g.Fixed=true;g.SortBy(0);Check(order()=="cbda","tabela fixa nao reordena");}
  }
 }
}
