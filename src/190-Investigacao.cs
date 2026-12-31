using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // ---- One operation, investigated after it happened. Everything here reads what was recorded and returns text and numbers; the engine never calls it.
 // Two times for everything: At = when it happened, Known = when the program learned it. Only Known says what a decision could have used.
 public sealed class CaseEvent {public DateTime At,Known;public string Kind,Title,Text,Ref;public Basis Nature=Basis.Fact;public bool Main;public double Late{get{return Math.Max(0,(Known-At).TotalSeconds);}}}
 // Engine = one of the flows that feed purchases and sales. The follow-up of the studies also asks prices, and the engine never sees them.
 public sealed class CaseQuote {public DateTime Known,Seen;public string Flow,Source,Ref;public double? Price,MC,Liquidity,Volume,Buys,Sells,Change;public bool Engine,Refused,Valid;
  public string Print{get{return QuoteLedger.Print(Price,Liquidity,Volume,Buys,Sells);}}}
 // One valid evaluation of the open position by the exit monitor. Rest = net of what was left, which the stop compares. Whole = net of the whole operation.
 public sealed class CaseReading {public DateTime Known;public double? Price,Gross,Rest,Whole,Exit,Liquidity,Volume,Buys,Sells;public string Why,Ref;public bool Sparse;}
 public sealed class CaseCash {public DateTime At;public bool Buy,Final;public double Amount;public double? Before,Pnl,Outcome,Price,Planned,DelayMs,QuoteMs,PhotoMs,LogAmount,LogCosts;public CostSheet Costs;public string Reason,Source,Ref;public double Signed{get{return Buy?-Amount:Amount;}}}
 // One rule of the entry, with the value that the program had. Pass null = not recorded.
 public sealed class CaseCheck {public string Rule,Value,Limit,State,Ref;public bool? Pass;public DateTime Known;}
 public sealed class CaseMissing {public string What,Why;}
 public sealed class CaseSilence {public DateTime From,To;public string Why,Ref;public double Seconds{get{return (To-From).TotalSeconds;}}}

 // The parameters of the agent as the decision recorded them (ReplayKey). Null = another format: the limits stay unknown.
 public sealed class CaseConfig {
  public string Engine;public double Amount,Fee,Gas,Slip,Target,Stop,Top,Dev,Trail;public bool Dynamic;
  public static CaseConfig Parse(string key){
   var p=(key??"").Split('|');if(p.Length<25||p[1]!="profiles-v2"||!p[4].StartsWith("C:",StringComparison.Ordinal)||!p[6].StartsWith("A:",StringComparison.Ordinal))return null;var v=new double[18];
   for(int i=0;i<18;i++)if(!double.TryParse(p[7+i],NumberStyles.Float,CultureInfo.InvariantCulture,out v[i]))return null;
   return new CaseConfig{Engine=p[0],Amount=v[0],Fee=v[1],Gas=v[2],Slip=v[3],Target=v[5],Stop=v[6],Top=v[10],Dev=v[11],Trail=v[16],Dynamic=v[17]==1};
  }
 }

 public sealed class OperationCase {
  public const string Version="I1";
  public string Id,Wallet,Symbol,Address,Pair,Dex,Strategy,Profile,Engine,ConfigKey,BuyReason;public CaseConfig Config;public DateTime Opened;public int MaxMinutes;public bool NoEntry;public double? Tax,WatchPrice,PlanPrice,EntryLiquidity;public EntryFacts Facts;
  // Only known when it ended.
  public DateTime Closed;public string ExitReason,Build;public bool Done,Drained;public TradeSheet Sheet;
  public DateTime From,To;public DateTime? Cut; // Cut = everything the program learned after it was taken away
  public bool Logs;public string BookIssue;public List<string> Sessions=new List<string>();
  public List<CaseEvent> Events=new List<CaseEvent>(),Simulated=new List<CaseEvent>();public bool Caused; // Simulated = the same operation in the simulator of front D. Caused = front A recorded why the price was missing
  public List<CaseQuote> Quotes=new List<CaseQuote>();public List<CaseReading> Readings=new List<CaseReading>();public List<CaseCash> Cash=new List<CaseCash>();
  public List<CaseCheck> Checks=new List<CaseCheck>();public List<CaseMissing> Missing=new List<CaseMissing>();public List<CaseSilence> Silences=new List<CaseSilence>();
  public bool Manual{get{return Strategy==null;}}
  public double Amount{get{return Cash.Where(x=>x.Buy).Sum(x=>x.Amount);}}
  public double? EntryPrice{get{var b=Cash.FirstOrDefault(x=>x.Buy);return b==null?null:b.Price;}}
  // The operation as it was known at that moment. A new object: what is shown from it cannot reach the future, because the future is not there.
  public OperationCase Upto(DateTime t){
   bool bought=!NoEntry&&Opened<=t,ended=Done&&Closed<=t;var c=new OperationCase{Id=Id,Wallet=Wallet,Symbol=Symbol,Address=Address,Pair=Pair,Dex=Dex,Strategy=Strategy,Profile=Profile,Engine=Engine,ConfigKey=bought?ConfigKey:"",Config=bought?Config:null,Opened=bought?Opened:DateTime.MinValue,MaxMinutes=MaxMinutes,NoEntry=NoEntry,
    Tax=bought?Tax:null,WatchPrice=bought?WatchPrice:null,PlanPrice=bought?PlanPrice:null,EntryLiquidity=bought?EntryLiquidity:null,Facts=bought?FactsAt(t):null,BuyReason=bought?BuyReason:null,From=From,To=t,Cut=t,Logs=Logs};
   if(ended){c.Closed=Closed;c.ExitReason=ExitReason;c.Build=Build;c.Done=true;c.Drained=Drained;c.Sheet=SheetAt(Sheet,t);c.BookIssue=BookIssue;c.Missing=Missing;c.Sessions=Sessions;}
   c.Events=Events.Where(x=>x.Known<=t).ToList();c.Quotes=Quotes.Where(x=>x.Known<=t).ToList();c.Readings=Readings.Where(x=>x.Known<=t).ToList();c.Cash=Cash.Where(x=>x.At<=t).ToList();c.Checks=Checks.Where(x=>x.Known<=t).ToList();c.Simulated=Simulated.Where(x=>x.Known<=t).ToList();c.Caused=c.Events.Any(x=>x.Title=="Sem preço confiável");c.Silences=Silences.Where(x=>x.To<=t).ToList();return c;
  }
  static T Clone<T>(T x){var js=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue};return js.Deserialize<T>(js.Serialize(x));}
  // The path of the entry record goes on being written while the position is open.
  EntryFacts FactsAt(DateTime t){if(Facts==null||Facts.Path.All(p=>Opened.AddMinutes(p.M)<=t))return Facts;var f=Clone(Facts);f.Path.RemoveAll(p=>Opened.AddMinutes(p.M)>t);return f;}
  static TradeSheet SheetAt(TradeSheet s,DateTime t){
   if(s==null||s.After.Values.All(a=>a.Seen!=DateTime.MinValue&&a.Seen.ToUniversalTime()<=t))return s;var c=Clone(s);foreach(var k in s.After.Where(a=>a.Value.Seen==DateTime.MinValue?t<s.Closed.ToUniversalTime().AddMinutes(65):a.Value.Seen.ToUniversalTime()>t).Select(a=>a.Key))c.After.Remove(k);if(c.After.Count<TradeSheet.Horizons.Length)c.Complete=false;return c;
  }
 }

 public sealed class CaseInput {public string Wallet,Issue;public LedgerPosition Position;public TradeSheet Sheet;public Dictionary<Trade,double> Before=new Dictionary<Trade,double>();public EntryFacts Facts;public int MaxMinutes;}

 // Rebuilds the operation from the wallet and from the lines the program wrote at the time. Slow: never in the thread of the window.
 public static class CaseReader {
  public const double Lead=20,Tail=65,Quiet=60; // minutes before the purchase and after the sale; seconds without a heartbeat
  static readonly HashSet<string> Everyone=new HashSet<string>{"system_health","lacunas","configuration_changes","atrasos_tela"};
  static readonly string[] Kinds={"position_events","custos","position_monitor","execution","decisions","viabilidade","quotes","cotacao_integridade","cotacao_confirmacao","exit_guard","quarentena","pool_reserve","risco_alertas","indicadores","security_audit","quote_cross","token_lifecycle","api_health","system_health","lacunas","configuration_changes","atrasos_tela","investigacao_entrada","posicao_sem_preco","cotacao_duvida","execucao_simulada"};
  sealed class Line {
   public readonly Dictionary<string,int> At=new Dictionary<string,int>(StringComparer.Ordinal);public string[] Cells;public string Ref;public DateTime Known;
   public string this[string name]{get{int i;return At.TryGetValue(name,out i)&&i<Cells.Length?Cells[i]:"";}} // a column that the build did not have reads as empty
   public double? N(string name){double v;return double.TryParse(this[name],NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&!double.IsNaN(v)&&!double.IsInfinity(v)?v:(double?)null;}
   public DateTime T(string name){return Time(this[name]);}
  }
  static DateTime Time(string s){DateTime t;return DateTime.TryParse(s,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out t)?DiagnosticsLog.Utc(t):DateTime.MinValue;}
  static DateTime Ms(DateTime t){return new DateTime(t.Ticks-t.Ticks%TimeSpan.TicksPerMillisecond,DateTimeKind.Utc);}
  static bool Same(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
  static string Or(string a,string b){return string.IsNullOrEmpty(a)?b:a;}

  public static OperationCase Read(CaseInput x,LogFileRef[] files){
   var p=x.Position;var s=x.Sheet;var c=new OperationCase{Id=IdOf(x.Wallet,p),Wallet=x.Wallet,Symbol=p.Symbol,Address=p.Address,Pair=p.Pair,Strategy=p.Strategy,Profile=p.Profile,Engine=p.Engine??"Legado",Opened=p.Opened,NoEntry=p.NoEntry,MaxMinutes=x.MaxMinutes,
    Done=p.Done&&p.Closed!=DateTime.MinValue,Closed=p.Done?p.Closed:DateTime.MinValue,ExitReason=p.Done?p.ExitReason:null,BookIssue=x.Issue,Sheet=s,Facts=x.Facts,BuyReason=p.Strategy==null?null:p.Trades.Where(t=>t.Side==Ledger.Purchase).Select(t=>t.Thesis).FirstOrDefault()};
   if(c.Sheet!=null){c.Dex=s.Dex;c.Build=s.Build;c.Drained=s.Drained;c.Tax=s.SellTax;c.EntryLiquidity=s.EntryLiquidity;if(c.Facts==null)c.Facts=s.Facts;}
   if(c.Facts!=null){var f=c.Facts;foreach(var q in f.Path)c.Readings.Add(new CaseReading{Known=c.Opened.AddMinutes(q.M),Gross=q.P,Whole=q.N,Liquidity=q.L,Volume=q.V,Buys=q.B,Sells=q.S,Price=q.P.HasValue&&p.Trades[0].FillPrice>0?p.Trades[0].FillPrice*(1+q.P/100):null,Sparse=true,Ref="ficha da operação"});
    c.WatchPrice=f.WatchPrice;c.PlanPrice=f.PlanPrice;c.ConfigKey=f.Config;if(!c.EntryLiquidity.HasValue)c.EntryLiquidity=f.Liquidity;if(!c.Tax.HasValue)c.Tax=f.SellTax;}
   foreach(var t in p.Trades){double before;c.Cash.Add(new CaseCash{At=t.Time.ToUniversalTime(),Buy=t.Side==Ledger.Purchase,Final=t.OutcomePnl.HasValue,Amount=t.Amount,Before=x.Before.TryGetValue(t,out before)?(double?)before:null,Pnl=t.Pnl,Outcome=t.OutcomePnl,Price=t.FillPrice,Planned=t.Side==Ledger.Purchase?t.PlannedPrice:null,DelayMs=t.DelayMs,QuoteMs=t.QuoteAgeMs,PhotoMs=t.PhotoAgeMs,Costs=t.Costs,Reason=p.Strategy==null&&t.Side==Ledger.Purchase?null:t.Thesis,Source=t.QuoteSource,Ref="histórico da carteira"});}
   c.From=c.Opened.AddMinutes(-Lead);c.To=(c.Done?c.Closed:c.Opened.AddMinutes(StudyRules.Duration(c.MaxMinutes))).AddMinutes(Tail);
   if(!string.IsNullOrEmpty(c.Address)&&files!=null)new Work(c).Read(files);
   foreach(var m in c.Cash)c.Events.Add(new CaseEvent{At=m.At,Known=m.At,Main=true,Kind=m.Buy?"compra":"venda",Title=m.Buy?"Compra simulada":m.Final?"Venda final":"Venda parcial",Text=(m.Buy?"Saíram ":"Entraram ")+Fmt.Money(m.Amount)+(m.Price>0?" pelo preço de referência "+Fmt.Price(m.Price):"")+(m.Buy||m.Reason==null?"":". "+Names.Human(m.Reason)),Ref=m.Ref});
   c.ConfigKey=c.ConfigKey??"";c.Config=CaseConfig.Parse(c.ConfigKey);
   c.Events=c.Events.OrderBy(e=>e.Known).ThenBy(e=>e.At).ToList();Lacks(c);return c;
  }
  public static string IdOf(string wallet,LedgerPosition p){return p.Trades.Select(t=>t.PositionId).FirstOrDefault(i=>!string.IsNullOrEmpty(i))??wallet+"|"+p.Key;}
  static void Lacks(OperationCase c){
   Action<bool,string,string> no=(gone,what,why)=>{if(gone)c.Missing.Add(new CaseMissing{What=what,Why=why});};
   no(string.IsNullOrEmpty(c.Address),"Contrato da operação","operação anterior à build 501, gravada só com o símbolo");
   no(!c.Logs,"Linha do tempo detalhada","os registros daquela sessão não estão mais no computador, ou são de antes da coleta");
   no(c.Logs&&c.Readings.All(r=>r.Sparse),"Leituras da posição a cada 5 s","nenhuma linha de position_monitor desta posição foi encontrada");
   no(c.NoEntry,"Compra","não está no histórico desta carteira");no(c.Facts==null,"Indicadores no instante da compra","a ficha da entrada existe desde a build 522");
   no(c.Checks.Count==0&&!c.Manual,"Avaliação das regras antes da compra","nenhuma linha de decisions aprovando este token antes da compra");no(c.Config==null,"Parâmetros usados","o registro da configuração não existe ou tem outro formato");
   no(c.Cash.Any(m=>m.Costs==null),"Componentes do custo","são gravados desde a build 521");no(c.Cash.Any(m=>!m.PhotoMs.HasValue),"Idade do conteúdo da cotação usada","é gravada desde a build 522");
   no(!c.Caused,"Causa de cada período sem preço","depende do estudo Qualidade das cotações das posições, desligado ou sem período registrado");no(c.Simulated.Count==0,"Execução com custos completos","depende do estudo Execução simulada, desligado ou sem registro desta operação");
   no(true,"Hora em que a fonte mediu o preço","a DEX Screener não informa. Só se sabe quando o programa recebeu cada conteúdo");
   no(true,"Preço de uma venda real","é simulação: nenhuma ordem foi enviada ao mercado, e taxa, gas, desvio e impacto são estimados pelos parâmetros");
  }

  sealed class Work {
   readonly OperationCase c;readonly string from,to;Line approved;string lastDecision;int causes;DateTime beat=DateTime.MinValue;string apiFault;int apiTimes;CaseEvent apiEvent;readonly Dictionary<string,string> last=new Dictionary<string,string>();readonly List<KeyValuePair<DateTime,CaseReading>> monitor=new List<KeyValuePair<DateTime,CaseReading>>();readonly HashSet<DateTime> refused=new HashSet<DateTime>();readonly Dictionary<DateTime,int> hold=new Dictionary<DateTime,int>();
   public Work(OperationCase o){c=o;from=o.From.ToString("yyyy-MM-ddTHH:mm:ss",CultureInfo.InvariantCulture);to=o.To.ToString("yyyy-MM-ddTHH:mm:ss",CultureInfo.InvariantCulture);}
   static DateTime Start(string session){DateTime t;return session.Length>=15&&DateTime.TryParseExact(session.Substring(0,15),"yyyyMMdd-HHmmss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out t)?t:DateTime.MinValue;}
   // The session that was open when the period begins, and the ones that began inside it.
   public void Read(LogFileRef[] all){
    var sessions=all.Select(f=>f.Session).Distinct().OrderBy(s=>s,StringComparer.Ordinal).ToList();var early=sessions.Where(s=>Start(s)<=c.From).ToList();var chosen=new HashSet<string>(sessions.Where(s=>Start(s)>c.From&&Start(s)<=c.To));if(early.Count>0)chosen.Add(early.Last());
    foreach(var session in chosen.OrderBy(s=>s,StringComparer.Ordinal)){
     bool any=false;Leave();foreach(var kind in Kinds){var parts=all.Where(f=>f.Session==session&&f.Kind==kind).OrderBy(f=>f.Part).ToArray();for(int i=0;i<parts.Length;i++){if(i+1<parts.Length&&string.CompareOrdinal(First(parts[i+1]),from)<=0)continue;if(i>0&&string.CompareOrdinal(First(parts[i]),to)>0)break;any|=File_(parts[i],kind);}}
     if(any)c.Sessions.Add(session);
    }
    Leave();Finish();
   }
   // Time of the first line of a part, without reading the rest of it.
   static string First(LogFileRef f){try{using(var r=new StreamReader(f.Open(),Encoding.UTF8)){r.ReadLine();var line=r.ReadLine();return line!=null&&line.Length>20?line.Substring(1,19):"";}}catch(IOException){return "";}catch(InvalidDataException){return "";}}
   bool File_(LogFileRef f,string kind){
    bool any=false;int n=0;string file=f.Name;try{using(var r=new StreamReader(f.Open(),Encoding.UTF8,true,65536)){string text;Line row=null;while((text=r.ReadLine())!=null){n++;
     if(row==null){row=new Line();var head=DeltaReader.Split(text);for(int i=0;i<head.Length;i++)row.At[head[i].TrimStart('\uFEFF')]=i;continue;}
     if(text.Length<22||text[0]!='"'||string.CompareOrdinal(text,1,from,0,19)<0||string.CompareOrdinal(text,1,to,0,19)>0)continue;bool common=Everyone.Contains(kind);if(!common&&text.IndexOf(c.Address,StringComparison.OrdinalIgnoreCase)<0)continue;
     row.Cells=DeltaReader.Split(text);if(row.Cells.Length<3)continue;row.Known=Time(row.Cells[0]);if(row.Known==DateTime.MinValue)continue;row.Ref=file+":L"+n;Take(kind,row);if(!common)c.Logs=any=true;}}
    }catch(IOException e){Broken(file,e);}catch(InvalidDataException e){Broken(file,e);}catch(UnauthorizedAccessException e){Broken(file,e);}return any;
   }
   void Broken(string file,Exception e){c.Missing.Add(new CaseMissing{What="Registro "+file,Why="não pôde ser lido inteiro ("+e.GetType().Name+")"});}
   CaseEvent Add(string kind,Line r,string title,string text,DateTime at,Basis nature=Basis.Fact,bool main=false){if(at==DateTime.MinValue||at>r.Known)at=r.Known;var e=new CaseEvent{Kind=kind,Title=title,Text=text,At=at,Known=r.Known,Ref=r.Ref,Nature=nature,Main=main};c.Events.Add(e);return e;}
   // Most states are written again every few minutes. Only a change is an event.
   bool Changed(string key,string value){string old;if(last.TryGetValue(key,out old)&&old==value)return false;last[key]=value;return true;}
   bool Mine(Line r,string wallet){return r[wallet]==c.Wallet;}
   bool Pool(Line r){return string.IsNullOrEmpty(c.Pair)||string.IsNullOrEmpty(r["par"])||Same(r["par"],c.Pair);}
   void Take(string kind,Line r){
    switch(kind){
     case "position_events":if(!Mine(r,"carteira")||!Same(r["ca"],c.Address))return;if(string.IsNullOrEmpty(c.Dex))c.Dex=r["dex"];bool buy=r["evento"]==Ledger.Purchase;var cash=Near(buy,r.Known);if(cash!=null&&!cash.LogAmount.HasValue){cash.LogAmount=r.N(buy?"custo":"recebido");cash.Ref=r.Ref;if(!cash.Price.HasValue)cash.Price=r.N("preco");}return;
     case "custos":if(!Mine(r,"carteira")||!Same(r["ca"],c.Address))return;var paid=Near(r["evento"]=="Compra",r.Known);if(paid!=null&&!paid.LogCosts.HasValue)paid.LogCosts=r.N("custo_total");return;
     case "position_monitor":if(!Same(r["ca"],c.Address)||!Pool(r))return;var key=Ms(r.T("entrada_utc"));int minutes;if(int.TryParse(r["prazo_min"],out minutes))hold[key]=minutes;if(!c.EntryLiquidity.HasValue)c.EntryLiquidity=r.N("liq_inicial");
      monitor.Add(new KeyValuePair<DateTime,CaseReading>(key,new CaseReading{Known=r.Known,Price=r.N("preco"),Gross=r.N("bruto_pct"),Rest=r.N("liquido_restante_pct"),Whole=r.N("resultado_total_pct"),Exit=r.N("saida_est_usd"),Liquidity=r.N("liq"),Volume=r.N("vol5"),Why=Or(r["motivo"],null),Ref=r.Ref}));return;
     case "execution":if(!Mine(r,"carteira")||!Pool(r))return;string what=r["evento"];if(string.IsNullOrEmpty(c.ConfigKey)&&r.Known<=c.Opened.AddSeconds(5))c.ConfigKey=r["config"];if(what=="Observacao previa"&&r.Known<=c.Opened&&!(c.Facts!=null&&c.Facts.WatchPrice.HasValue))c.WatchPrice=r.N("preco_planejado");if(what=="Ordem em fila"&&r.Known<=c.Opened&&!c.PlanPrice.HasValue)c.PlanPrice=r.N("preco_planejado");
      var ms=r.N("latencia_ms");Add("ordem",r,Names.Human(what),Names.Human(r["motivo"])+", preço "+Fmt.Price(r.N("preco_decisao")??r.N("preco_planejado"))+(what=="Executada"&&ms.HasValue?", "+Sec(ms/1000)+" depois da ordem, "+Fmt.Change(r.N("desvio_pct"))+" sobre o preço dela":""),r.Known,Basis.Fact,true);return;
     case "decisions":if(!Mine(r,"perfil")||!Pool(r))return;string why=r["motivo_final"];if(r.Known<=c.Opened&&Passed(r))approved=Copy(r);if(why==lastDecision)return;lastDecision=why;Add("avaliacao",r,"Avaliação das regras",Names.Human(why)+", nota "+Fmt.Score(r.N("score"))+", liquidez "+Fmt.Usd(r.N("liquidez"))+", volume 5 min "+Fmt.Usd(r.N("volume_5m")),r.Known);return;
     case "viabilidade":if(!Mine(r,"carteira")||r["momento"]!="Compra"||!Pool(r)||Math.Abs((r.Known-c.Opened).TotalSeconds)>5)return;Add("custo",r,"Conta de custo na compra","ida e volta "+Fmt.Pct(r.N("ida_e_volta_pct"))+", precisava subir "+Fmt.Pct(r.N("alta_empatar_pct"))+" para empatar",r.Known,Basis.Estimate);return;
     case "quotes":if(!Pool(r)){if(Changed("outro par",r["par"]))Add("cotacao",r,"Outro pool do mesmo token",Fmt.Short(r["par"])+", preço "+Fmt.Price(r.N("preco"))+". Não vale para esta posição",r.Known);return;}string flow=r["contexto"];
      c.Quotes.Add(new CaseQuote{Known=r.Known,Seen=r.T("cotacao_utc"),Flow=flow,Engine=flow.IndexOf("acompanhamento",StringComparison.OrdinalIgnoreCase)<0&&flow.IndexOf("shadow",StringComparison.OrdinalIgnoreCase)<0,Source=r["fonte"],Price=r.N("preco"),MC=r.N("mc"),Liquidity=r.N("liquidez"),Volume=r.N("vol5m"),Buys=r.N("buy5m"),Sells=r.N("sell5m"),Change=r.N("variacao5m"),Valid=r["identidade_valida"]!="False",Ref=r.Ref});return;
     case "cotacao_integridade":if(!Pool(r))return;if(r["resultado"].IndexOf("recusada",StringComparison.Ordinal)>=0)refused.Add(r.T("recebido_utc"));if(Changed("integridade",r["resultado"]+r["preco_recebido"]))Add("cotacao",r,"Cotação "+r["resultado"].ToLowerInvariant(),"chegou "+Fmt.Price(r.N("preco_recebido"))+", o programa usava "+Fmt.Price(r.N("preco_em_uso")),r.T("primeira_vez_utc"));return;
     case "cotacao_confirmacao":if(Mine(r,"carteira")&&Pool(r))Add("ordem",r,"Ordem esperou outra cotação",Names.Human(r["evento"]),r.Known);return;
     case "exit_guard":if(Pool(r)&&(Changed("imposto",r["estado"])||r["estado"].StartsWith("Sem",StringComparison.Ordinal)))Add("contrato",r,"Imposto de venda",Names.Human(r["estado"]),r.Known);return;
     case "quarentena":if(Mine(r,"carteira")&&Pool(r)&&Changed("quarentena",r["evento"]+r["etapa"]))Add("liquidez",r,"Liquidez suspeita",Names.Human(r["evento"])+": "+Names.Human(r["motivo"])+", "+Names.Human(r["leitura"]),r.T("inicio_utc"),Basis.Fact,true);return;
     case "pool_reserve":if(Pool(r)&&Changed("reserva",r["vazio"]+r["motivo"]))Add("liquidez",r,"Leitura do pool na BNB Chain",(r["vazio"]=="True"?"sem saldo":r["vazio"]=="False"?"com saldo":"sem resposta")+(r["motivo"]==""?"":", "+Names.Human(r["motivo"]))+", bloco "+Or(r["bloco"],"ND"),r.T("bloco_utc"),r["vazio"]==""?Basis.Missing:Basis.Fact);return;
     case "risco_alertas":if(Pool(r)&&Changed("risco"+r["caso"],r["evento"]+r["veredito"]))Add("risco",r,"Estudo de rug pull (não decide)",Names.Human(r["evento"])+(r["veredito"]==""?"":": "+Names.Human(r["veredito"])),r.T("suspeita_utc"),r["veredito"]=="confirmado"?Basis.Fact:Basis.Estimate);return;
     case "indicadores":if(Pool(r)&&(r["valor"]!=""||r["texto"]!="")&&Changed("i"+r["indicador"],r["valor"]+r["texto"])){DateTime learned=r.T("conhecido_utc"),block=r.T("bloco_utc");var e=Add("estudo",r,"Estudo: "+MainForm.Title(r["indicador"]),Or(Names.Human(r["texto"]),r["valor"])+", "+Or(r["fonte"],"sem fonte"),block!=DateTime.MinValue?block:learned,r["estado"].StartsWith("Comprovad",StringComparison.OrdinalIgnoreCase)?Basis.Fact:Basis.Estimate);if(learned>e.Known)e.Known=learned;}return;
     case "security_audit":if(Pool(r)&&Changed("auditoria",r["honeypot"]+"|"+r["mint"]+"|"+r["blacklist"]+"|"+r["cannot_sell_all"]+"|"+r["buy_tax"]+"|"+r["sell_tax"]+"|"+r["goplus_status"]))Add("contrato",r,"Auditoria do contrato",Or(r["goplus_status"],"ND")+": honeypot "+Flag(r["honeypot"])+", mint "+Flag(r["mint"])+", blacklist "+Flag(r["blacklist"])+", imposto "+Fmt.Pct(r.N("buy_tax"))+" e "+Fmt.Pct(r.N("sell_tax")),r.T("consulta_goplus_utc"));return;
     case "quote_cross":if(Pool(r)&&Changed("segunda",r["resultado"]))Add("cotacao",r,"Segunda fonte de preço",Names.Human(r["resultado"])+": "+Fmt.Price(r.N("preco_primario"))+" e "+Fmt.Price(r.N("preco_secundario")),r.T("utc_secundario"));return;
     case "token_lifecycle":if(Pool(r)&&r["evento"]!="Atualizacao")Add("radar",r,"Radar",Names.Human(r["evento"]),r.Known);return;
     case "api_health":if(r["fonte"].StartsWith("estudo P1 ",StringComparison.Ordinal))return; // the sources of the studies, also of other networks, never reach this operation
      if(r["erro"]!="True"&&r["resposta_vazia"]!="True"){if(r["fonte"].IndexOf("dexscreener",StringComparison.OrdinalIgnoreCase)>=0){Repeated();apiFault=null;}return;}
      string fault=r["fonte"]+", "+r["status"];if(fault==apiFault&&(r.Known-apiEvent.Known).TotalMinutes<5){apiTimes++;apiLast=r.Known;return;}Repeated();apiFault=fault;apiTimes=1;apiEvent=Add("fonte",r,"Consulta sem resposta útil",fault,r.Known);return;
     case "system_health":if(beat!=DateTime.MinValue&&(r.Known-beat).TotalSeconds>Quiet)Silent(beat,r.Known,"o programa ficou sem bater",r.Ref);if(r["evento"]=="Inicio"||r["evento"]=="Encerramento")Add("programa",r,r["evento"]=="Inicio"?"Programa aberto":"Programa fechado","sessão "+r["sessao"],r.Known,Basis.Fact,true);beat=r.Known;return;
     case "lacunas":Silent(r.T("inicio_utc"),r.T("fim_utc"),"registros interrompidos: "+Names.Human(r["causa"]),r.Ref);return;
     case "configuration_changes":if(Changed("config",r["config_key"])&&r.Known>c.Opened)Add("configuracao",r,"Configuração gravada","os parâmetros foram registrados de novo durante a operação",r.Known);return;
     case "investigacao_entrada":if(Mine(r,"carteira")&&Pool(r)&&Changed("i"+r["indicador"],r["valor"]+r["texto"])){DateTime said=r.T("conhecido_utc");var e=Add("estudo",r,"Estudo: "+MainForm.Title(r["indicador"]),Or(Names.Human(r["texto"]),Or(r["valor"],"sem valor"))+", "+Or(r["fonte"],"sem fonte"),said,r["estado"].StartsWith("Comprovad",StringComparison.OrdinalIgnoreCase)?Basis.Fact:Basis.Estimate);if(said!=DateTime.MinValue&&said<e.Known)e.Known=said;}return;
    // Written by front A (quotes) and front D (execution) when their studies are on. Without them there is no row, and the screen says so.
    case "posicao_sem_preco":if(Mine(r,"carteira")&&Pool(r)){causes++;Add("lacuna",r,"Sem preço confiável",CaseReader.Sec(r.N("duracao_s"))+", causa: "+Names.Human(r["causa"])+(r.N("variacao_pct").HasValue?", preço "+Fmt.Change(r.N("variacao_pct"))+" no período":"")+(r["encerrada_antes"]=="True"?", a posição fechou no meio":""),r.T("inicio_utc"),Basis.Fact,true);}return;
    case "cotacao_duvida":if((r["carteira"]==""||Mine(r,"carteira"))&&Pool(r)&&Changed("duvida",r["causa"]+r["motivo"]))Add("cotacao",r,"Preço duvidoso",Names.Human(Or(r["causa"],r["motivo"])),r.T("inicio_utc"));return;
    case "execucao_simulada":if(r["id_posicao"]!=c.Id)return;var parts=r.At.Keys.Where(k=>k.EndsWith("_usd",StringComparison.Ordinal)&&r.N(k).HasValue).Select(k=>Names.Human(k.Substring(0,k.Length-4).Replace('_',' '))+" "+Fmt.Signed(r.N(k)));
     c.Simulated.Add(new CaseEvent{At=r.Known,Known=r.Known,Ref=r.Ref,Kind="execucao",Nature=parts.Any()?Basis.Estimate:Basis.Missing,Title=Or(Names.Human(r["cenario"]),"Execução simulada"),Text=parts.Any()?string.Join(", ",parts)+(r["confere_com_a_carteira"]=="False"?". Não confere com a carteira: não use em uma soma":""):"Comparação indisponível: "+Or(Names.Human(r["motivo_ausencia"]),"sem motivo registrado")});return;
    case "atrasos_tela":Add("programa",r,"Programa parado","a janela ficou "+Sec(r.N("atraso_ms")/1000)+" sem responder"+(r["etapas"]==""?"":" em "+r["etapas"]),r.T("inicio_utc"));return;
    }
   }
   // Written with the hour of the last one: before that, nobody knew how many would come.
   DateTime apiLast;void Repeated(){if(apiTimes>1)c.Events.Add(new CaseEvent{At=apiEvent.Known,Known=apiLast,Kind="fonte",Title="A mesma falha se repetiu",Text=apiFault+", "+apiTimes+" vezes em "+Sec((apiLast-apiEvent.Known).TotalSeconds),Ref=apiEvent.Ref});apiTimes=0;}
   static string Flag(string v){return v=="0"?"não":v=="1"?"sim":"ND";}
   static Line Copy(Line r){var x=new Line{Cells=r.Cells,Ref=r.Ref,Known=r.Known};foreach(var a in r.At)x.At[a.Key]=a.Value;return x;}
   static bool Passed(Line r){foreach(var g in new[]{"mercado","contrato","grafico","bsc","setup_custo"})if(r[g]!="OK")return false;return true;}
   CaseCash Near(bool buy,DateTime at){return c.Cash.Where(m=>m.Buy==buy&&Math.Abs((m.At-at).TotalSeconds)<5).OrderBy(m=>Math.Abs((m.At-at).Ticks)).FirstOrDefault();}
   void Silent(DateTime a,DateTime b,string why,string at){if(a!=DateTime.MinValue&&b>a)c.Silences.Add(new CaseSilence{From=a,To=b,Why=why,Ref=at});}
      void Leave(){beat=DateTime.MinValue;}
   void Finish(){
    Repeated();c.Caused=causes>0;
    // The line says when the position was bought, and not the wallet. The purchase of this wallet is the last one not later than its own record.
    var mine=monitor.Select(m=>m.Key).Distinct().Where(k=>k<=Ms(c.Opened).AddMilliseconds(1)&&(c.Opened-k).TotalSeconds<5).OrderByDescending(k=>k).ToArray();
    if(mine.Length>0){c.Readings=monitor.Where(m=>m.Key==mine[0]).Select(m=>m.Value).OrderBy(m=>m.Known).ToList();int h;if(hold.TryGetValue(mine[0],out h))c.MaxMinutes=h;}
    foreach(var q in c.Quotes)if(refused.Contains(q.Seen))q.Refused=true;c.Quotes=c.Quotes.OrderBy(q=>q.Known).ToList();
    var ends=c.Events.Where(e=>e.Kind=="programa"&&e.Title=="Programa aberto").Select(e=>e.Known).OrderBy(t=>t).ToArray();
    foreach(var open in ends.Skip(c.Sessions.Count>1?0:ends.Length)){var before=c.Events.Where(e=>e.Known<open&&e.Kind=="programa"&&e.Title=="Programa fechado").Select(e=>(DateTime?)e.Known).LastOrDefault()??c.Readings.Where(r=>r.Known<open).Select(r=>(DateTime?)r.Known).LastOrDefault();if(before.HasValue)Silent(before.Value,open,"o programa ficou fechado",null);}
    foreach(var s in c.Silences.Where(s=>c.Opened<s.To&&(!c.Done||s.From<c.Closed)))c.Events.Add(new CaseEvent{At=s.From,Known=s.To,Kind="lacuna",Title="Período sem observação",Text=s.Why+" por "+Sec(s.Seconds),Ref=s.Ref,Main=true,Nature=Basis.Missing});
    if(approved!=null){Rules(approved);if(string.IsNullOrEmpty(c.ConfigKey))c.ConfigKey=approved["config"];if(!c.Tax.HasValue)c.Tax=approved.N("sell_tax");}
   }
   // The rules in the order of the engine, with the value and the limit of that moment. The verdict is the recorded one; nothing is judged again.
   void Rules(Line d){
    var p=d["config"].IndexOf("|profiles-v2|",StringComparison.Ordinal)>0?PaperProfile.Find(d["perfil_elegivel"]):null;var k=CaseConfig.Parse(d["config"]);
    Action<string,string,string,string> add=(rule,value,limit,state)=>c.Checks.Add(new CaseCheck{Rule=rule,Value=string.IsNullOrEmpty(value)?Fmt.None:value,Limit=limit??"",State=state=="OK"?"Passou":state==""||state=="ND"?"Não registrado":Names.Human(state),Pass=state=="OK"?true:state==""||state=="ND"?(bool?)null:false,Known=d.Known,Ref=d.Ref});
    Func<double?,string> min=v=>v.HasValue?"mínimo "+Fmt.Usd(v):"limite não registrado";Func<string,string> yes=v=>v=="False"?"OK":v=="True"?"Bloqueado":"";
    add("Perfil elegível",d["perfil_elegivel"],"",d["mercado"]);add("Liquidez do pool",Fmt.Usd(d.N("liquidez")),min(p==null?(double?)null:p.MinLiq),d["liq_gate"]);add("Volume em 5 min",Fmt.Usd(d.N("volume_5m")),min(p==null?(double?)null:p.MinVol),d["vol_gate"]);
    add("Momentum",Fmt.Change(d.N("variacao5m"))+", "+Fmt.Count(d.N("buys"))+" compras e "+Fmt.Count(d.N("sells"))+" vendas","alta em 5 min e mais compras que vendas",d["momentum_gate"]);add("Nota de oportunidade",Fmt.Score(d.N("score")),p==null?"limite não registrado":"mínimo "+Fmt.Score(p.MinScore),d["score_gate"]);
    add("Market cap",Fmt.Usd(d.N("mc")),Fmt.Usd(d.N("limite_mc_min"))+" a "+Fmt.Usd(d.N("limite_mc_max")),d["mercado"]);add("Idade do pool",Fmt.Age(d.N("idade_pool_min")),"faixa do perfil",d["mercado"]);
    add("Contrato","honeypot "+Flag(d["honeypot"])+", mint "+Flag(d["mint"])+", blacklist "+Flag(d["blacklist"])+", imposto "+Fmt.Pct(d.N("buy_tax"))+" e "+Fmt.Pct(d.N("sell_tax")),"sem alerta, impostos até 5%",d["contrato"]);
    add("Concentração","top "+Fmt.Pct(d.N("top_efetivo")??d.N("top_eoa"))+", criador "+Fmt.Pct(d.N("creator_pct")),k==null?"limite não registrado":"top até "+Fmt.Pct(k.Top)+", criador até "+Fmt.Pct(k.Dev),d["contrato"]);
    add("Gráfico",Or(d["estrutura"],Fmt.None)+", "+Or(d["candles"],"0")+" candles","12 candles recentes e sem baixa",d["grafico"]);add("Transferências na BNB Chain",Or(d["transferencias"],Fmt.None)+" na amostra, "+Fmt.Pct(d.N("creator_overlap"))+" ligadas ao criador","sem coordenação aparente",d["bsc"]);
    add("Estratégia e custo",Names.Label(Or(d["setup"],Fmt.None))+(d["setup_detalhe"]==""?"":". "+d["setup_detalhe"]),"setup presente e custo menor que o stop",d["setup_custo"]);add("Segunda fonte de preço",Names.Human(d["cotacao_dupla"]),"duas fontes parecidas",d["cotacao_dupla"]);
    add("Limite de perda do dia",d["limite_diario"]=="False"?"livre":"atingido","",yes(d["limite_diario"]));add("Token já operado",d["ja_operado"]=="False"?"não":"sim","uma vez por carteira",yes(d["ja_operado"]));add("Vagas da carteira",d["max_posicoes"]=="False"?"havia vaga":"cheia",Or(d["limite_posicoes"],Fmt.None)+" posições",yes(d["max_posicoes"]));add("Saldo",d["saldo_insuficiente"]=="False"?"suficiente":"insuficiente","",yes(d["saldo_insuficiente"]));
   }
  }
  public static string Sec(double? s){return !s.HasValue?Fmt.None:s<10?s.Value.ToString("0.0",CultureInfo.GetCultureInfo("pt-BR"))+" s":s<120?s.Value.ToString("0")+" s":Fmt.Span(TimeSpan.FromSeconds(s.Value));}
 }
}
