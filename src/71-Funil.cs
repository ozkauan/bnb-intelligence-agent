using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 public enum GateStage {Market,Contract,Confirmation,Setup,Wallet}
 // Rejection = the rule has its answer and said no. Pending = the answer has not arrived. Source = the source failed.
 // Contradiction = the sources cannot all be right, and the entry stays blocked. Research = this kind of pool is only studied.
 public enum BlockKind {Rejection,Pending,Source,Contradiction,Research}
 public sealed class Blocker {
  public GateStage Stage;public BlockKind Kind;public string Text,Detail;
  public string Shown{get{string s=Names.Human(Text);if(s.StartsWith("Nenhum perfil: ",StringComparison.Ordinal))s=s.Substring(15);return string.IsNullOrEmpty(Detail)?s:s+": "+Detail;}}
  public static string Label(BlockKind k){switch(k){case BlockKind.Rejection:return "Reprovado";case BlockKind.Pending:return "Aguardando";case BlockKind.Source:return "Falha de fonte";case BlockKind.Contradiction:return "Divergência ou suspeita";default:return "Só pesquisa";}}
 }

 // The engine stops at the first rule that fails, so it knows one reason. These lists walk the same rules in the same order without stopping.
 // Property tests compare the first item with the engine's own answer; the engine never reads them.
 public static class Blockers {
  static string F0(double v){return v.ToString("F0");}
  public static List<Blocker> Market(PaperProfile p,ProfileLimits limit,Token t,string prefix=""){
   var list=new List<Blocker>();Action<BlockKind,string,string> add=(kind,text,detail)=>list.Add(new Blocker{Stage=GateStage.Market,Kind=kind,Text=prefix+text,Detail=detail});
   if(t==null||!(t.Price>0)||t.Frozen||DateTime.UtcNow-t.Seen>=TimeSpan.FromMinutes(2))add(BlockKind.Pending,"Cotacao desatualizada",t!=null&&t.Frozen?"a fonte repete os mesmos números desde "+t.FirstSeen.ToLocalTime().ToString("HH:mm:ss"):t==null||t.Seen==DateTime.MinValue?null:t.Price>0?Fmt.Ago(t.Seen):"sem preço");if(t==null)return list;
   if(t.Blocked||t.Mint==1||t.Blacklist==1)add(BlockKind.Rejection,"Alerta critico contrato",TokenMetrics.ContractIssue(t));
   bool pool=PoolIdentity.Executable(t);if(!pool)add(BlockKind.Research,"Cotacao: "+PoolIdentity.Kind(t)+" (somente pesquisa)",null);
   if(pool&&t.Price>0&&!ObservationResearch.MarketQuote(t)||!pool&&!ObservationResearch.MarketQuote(t)&&t.Liquidity.HasValue&&t.Liquidity<=0)add(BlockKind.Pending,"Cotacao: preco / liquidez nao verificavel",t.Liquidity<=0?"liquidez zero":null);
   if(!t.Volume.HasValue)add(BlockKind.Pending,"Volume 5m nao verificado",null);
   if(t.Liquidity<p.MinLiq)add(BlockKind.Rejection,"Liquidez abaixo de "+F0(p.MinLiq),"tem "+Fmt.Usd(t.Liquidity));
   if(t.Volume<p.MinVol)add(BlockKind.Rejection,"Volume 5m abaixo de "+F0(p.MinVol),"tem "+Fmt.Usd(t.Volume));
   if(!t.Change.HasValue||!t.Buys.HasValue||!t.Sells.HasValue)add(BlockKind.Pending,"Momentum: dados ausentes",null);
   if(t.Change<=0||t.Buys<=t.Sells)add(BlockKind.Rejection,"Momentum nao confirmado",Fmt.Change(t.Change)+", "+Fmt.Count(t.Buys)+" compras e "+Fmt.Count(t.Sells)+" vendas");
   if(t.Opportunity<p.MinScore)add(BlockKind.Rejection,"Oportunidade abaixo de "+F0(p.MinScore),"nota "+Fmt.Score(t.Opportunity));
   if(!ObservationResearch.Positive(t.MC))add(BlockKind.Pending,"Market cap nao verificado",null);else if(t.MC<limit.MinMC)add(BlockKind.Rejection,"Market cap abaixo do minimo",Fmt.Usd(t.MC)+", mínimo "+Fmt.Usd(limit.MinMC));else if(t.MC>limit.MaxMC)add(BlockKind.Rejection,"Market cap acima do maximo",Fmt.Usd(t.MC)+", máximo "+Fmt.Usd(limit.MaxMC));
   if(!t.Age.HasValue||t.Age<0||double.IsNaN(t.Age.Value)||double.IsInfinity(t.Age.Value))add(BlockKind.Pending,"Idade do pool nao verificada",null);else if(t.Age<limit.MinAge)add(BlockKind.Rejection,"Pool jovem demais",Fmt.Age(t.Age)+", mínimo "+Fmt.Age(limit.MinAge));else if(t.Age>limit.MaxAge)add(BlockKind.Rejection,"Pool acima da idade maxima",Fmt.Age(t.Age)+", máximo "+Fmt.Age(limit.MaxAge));
   return list;
  }
  public static List<Blocker> Contract(Token t,double topLimit,double devLimit){
   var list=new List<Blocker>();Action<BlockKind,string,string> add=(kind,text,detail)=>list.Add(new Blocker{Stage=GateStage.Contract,Kind=kind,Text=text,Detail=detail});var pm=t.Permission;bool rpc=pm!=null&&pm.Fresh(t);
   if(rpc&&pm.NoCode)add(BlockKind.Rejection,"Alerta critico: endereco sem contrato na BNB Chain",null);
   if(t.Blocked||t.Mint==1||t.Blacklist==1)add(BlockKind.Rejection,"Alerta critico contrato",TokenMetrics.ContractIssue(t));
   // Without a recent audit every other field of GoPlus is unknown or old, so nothing more can be said about it.
   if(!t.RecentSecurity)add(string.IsNullOrEmpty(t.SecurityIssue)?BlockKind.Pending:BlockKind.Source,string.IsNullOrEmpty(t.SecurityIssue)?"Aguardando auditoria GoPlus":"Falha de fonte GoPlus",string.IsNullOrEmpty(t.SecurityIssue)?t.SecuritySeen==DateTime.MinValue?null:"a última venceu "+Fmt.Ago(t.SecuritySeen.AddMinutes(5)):t.SecurityIssue);
   else{
    if(!string.IsNullOrEmpty(t.OwnerRisks))add(BlockKind.Rejection,"Alerta critico contrato: "+t.OwnerRisks,null);
    var absent=PaperProfile.Missing(t);if(absent.Length>0)add(absent.Contains("honeypot")&&t.EffectiveHoney==1||absent.Contains("cannot_sell_all")&&t.CannotSell==1||absent.Contains("mint")&&t.Mint==1||absent.Contains("blacklist")&&t.Blacklist==1?BlockKind.Rejection:BlockKind.Pending,"Permissoes nao verificadas: "+string.Join(", ",absent),null);
    if(!string.IsNullOrEmpty(t.OwnerMissing))add(BlockKind.Pending,"Permissoes nao verificadas: "+t.OwnerMissing,null);
    if(!t.EffectiveBuyTax.HasValue||!t.EffectiveSellTax.HasValue)add(BlockKind.Pending,"Impostos nao verificados",null);
    if(t.EffectiveBuyTax>5||t.EffectiveSellTax>5||t.EffectiveBuyTax<0||t.EffectiveSellTax<0)add(BlockKind.Rejection,"Impostos acima de 5% ou invalidos","compra "+Fmt.Pct(t.EffectiveBuyTax)+", venda "+Fmt.Pct(t.EffectiveSellTax));
   }
   if(rpc&&pm.Paused==true)add(BlockKind.Rejection,"Alerta critico: paused no RPC",null);
   if(rpc&&pm.Proxy&&(t.SecurityFields??"").Contains("proxy=0"))add(BlockKind.Contradiction,"Divergencia: proxy RPC / GoPlus",null);
   if(!t.RecentSecurity)return list;
   var h=t.HolderVerified;bool proof=h!=null&&h.Fresh(t);
   if(!t.EffectiveTop.HasValue||!t.KnownDev.HasValue)add(BlockKind.Pending,"Distribuicao insuficiente: "+(!t.EffectiveTop.HasValue?"Top EOA ":"")+(!t.KnownDev.HasValue?"creator":""),t.DevIssue!=null?"criador informado com "+t.DevIssue:!t.EffectiveTop.HasValue&&h!=null&&!proof?"a leitura na BNB Chain falhou ("+h.Issue+")":null);
   bool top=t.EffectiveTop>topLimit,dev=t.Dev>devLimit;
   if(top||dev)add(!top&&DataTrace.CreatorContradiction(t)?BlockKind.Contradiction:BlockKind.Rejection,"Concentracao acima do limite",string.Join(" e ",new[]{top?"top 10 com "+Fmt.Pct(t.EffectiveTop)+", limite "+Fmt.Pct(topLimit):null,dev?"criador com "+Fmt.Pct(t.Dev)+", limite "+Fmt.Pct(devLimit):null}.Where(x=>x!=null)));
   if(proof){
    if(t.Top.HasValue&&Math.Abs(t.Top.Value-h.Top.Value)>5)add(BlockKind.Contradiction,"Divergencia Top EOA","GoPlus "+Fmt.Pct(t.Top)+", RPC "+Fmt.Pct(h.Top));
    if(h.OtherContracts>topLimit)add(BlockKind.Rejection,"Concentracao em contratos nao classificados",Fmt.Pct(h.OtherContracts)+" da oferta");
    if(t.Dev.HasValue&&h.CreatorBalance.HasValue&&Math.Abs(t.Dev.Value-h.CreatorBalance.Value)>2)add(BlockKind.Contradiction,"Divergencia creator GoPlus/RPC","GoPlus "+Fmt.Pct(t.Dev)+", RPC "+Fmt.Pct(h.CreatorBalance));
   }
   if(h!=null&&h.State=="ND / divergencia"&&h.Issue!=null&&h.Issue.IndexOf("diverge",StringComparison.OrdinalIgnoreCase)>=0&&DateTime.UtcNow-h.Seen<TimeSpan.FromMinutes(5))add(BlockKind.Contradiction,"Divergencia de holders verificada",h.Issue);
   return list;
  }
  // For the rules that already answer with a single reason.
  public static BlockKind KindOf(string reason){
   string c=ObservationResearch.Category(reason);if(c=="Falha de fonte")return BlockKind.Source;
   if(reason.StartsWith("Cotacao: divergencia",StringComparison.Ordinal))return BlockKind.Contradiction;
   return c=="Dados pendentes"||reason.StartsWith("Aguardando",StringComparison.Ordinal)||reason.StartsWith("Candles adiados",StringComparison.Ordinal)||reason.StartsWith("Amostra BSC pequena",StringComparison.Ordinal)||reason.StartsWith("Vinculos creator",StringComparison.Ordinal)||reason.StartsWith("Cotacao: aguardando",StringComparison.Ordinal)||reason.StartsWith("Preço antigo",StringComparison.Ordinal)||reason.StartsWith("Risco desconhecido",StringComparison.Ordinal)?BlockKind.Pending:BlockKind.Rejection;
  }
 }

 public enum FunnelGroup {Research,Data,Market,Contract,Audit,Confirmation,Setup,Wallet,Approved,Ongoing}
 // The classes exclude each other: every token of the cycle is in exactly one of them, so their sum is the number of tokens evaluated.
 public sealed class FunnelClass {
  public readonly string Key,Name,Help;public readonly FunnelGroup Group;FunnelClass(string key,FunnelGroup group,string name,string help){Key=key;Group=group;Name=name;Help=help;}
  public static readonly FunnelClass[] All={
   new FunnelClass("curva",FunnelGroup.Research,"Curva Four.meme","O token ainda não migrou. Não existe pool na DEX para simular."),
   new FunnelClass("pool",FunnelGroup.Research,"Pool incompatível","Pool sem endereço próprio, sem liquidez ou não identificado. Fica só para pesquisa."),
   new FunnelClass("dados",FunnelGroup.Data,"Dados de mercado insuficientes","Falta preço, volume, variação, negócios, market cap ou idade. Sem o dado, a regra não pode ser aplicada."),
   new FunnelClass("liquidez",FunnelGroup.Market,"Liquidez","Liquidez abaixo do mínimo do perfil."),
   new FunnelClass("volume",FunnelGroup.Market,"Volume","Volume de 5 min abaixo do mínimo do perfil."),
   new FunnelClass("momentum",FunnelGroup.Market,"Momentum","Preço sem alta em 5 min ou vendas iguais ou maiores que as compras."),
   new FunnelClass("oportunidade",FunnelGroup.Market,"Oportunidade","Nota de atividade abaixo do mínimo do perfil."),
   new FunnelClass("mc",FunnelGroup.Market,"Market cap","Fora da faixa do perfil."),
   new FunnelClass("idade",FunnelGroup.Market,"Idade do pool","Fora da faixa do perfil."),
   new FunnelClass("seguranca",FunnelGroup.Contract,"Segurança do contrato","Honeypot, mint, blacklist, venda bloqueada, poderes do dono, imposto ou contrato inexistente."),
   new FunnelClass("concentracao",FunnelGroup.Contract,"Concentração","Top 10, criador ou contratos não classificados acima do limite."),
   new FunnelClass("contradicao",FunnelGroup.Contract,"Dados suspeitos","As fontes divergem, ou a leitura não combina com o que se vê no pool. A entrada fica bloqueada."),
   new FunnelClass("goplus",FunnelGroup.Audit,"Aguardando GoPlus","A auditoria base ainda não respondeu, venceu ou falhou."),
   new FunnelClass("permissoes",FunnelGroup.Audit,"Permissões desconhecidas","A fonte respondeu, mas sem algum campo obrigatório."),
   new FunnelClass("distribuicao",FunnelGroup.Audit,"Distribuição pendente","Falta o top 10 ou o saldo do criador."),
   new FunnelClass("rpc",FunnelGroup.Audit,"Aguardando RPC","Falta a leitura do contrato na BNB Chain."),
   new FunnelClass("grafico",FunnelGroup.Confirmation,"Aguardando gráfico","Faltam 12 candles recentes de 1 min."),
   new FunnelClass("grafico_nao",FunnelGroup.Confirmation,"Gráfico reprovado","Estrutura de baixa ou candles uniformes demais."),
   new FunnelClass("transferencias",FunnelGroup.Confirmation,"Transferências","A amostra na BNB Chain falta, é pequena ou tem indício de coordenação."),
   new FunnelClass("setup",FunnelGroup.Setup,"Sem setup","Nenhuma estratégia reconhece este momento do token."),
   new FunnelClass("custos",FunnelGroup.Setup,"Custos","A ida e a volta custariam tanto quanto o stop, ou falta um dado do custo."),
   new FunnelClass("cotacao",FunnelGroup.Setup,"Segunda cotação","Falta o preço de uma fonte independente, ou as duas divergem."),
   new FunnelClass("risco",FunnelGroup.Wallet,"Gestão de risco","Limite de perda, exposição, drawdown, vagas, saldo ou contrato já operado."),
   new FunnelClass("elegivel",FunnelGroup.Approved,"Elegível","Passou em todas as regras neste momento."),
   new FunnelClass("confirmando",FunnelGroup.Ongoing,"Em confirmação","Aprovado em um ciclo anterior ou neste. Espera nova cotação e nova atividade."),
   new FunnelClass("fila",FunnelGroup.Ongoing,"Ordem em fila","Já decidido. Espera um preço posterior à decisão."),
   new FunnelClass("posicao",FunnelGroup.Ongoing,"Posição aberta","Já comprado nesta carteira. Não é uma aprovação deste ciclo, e o pool pode ter mudado desde a compra.")};
  static readonly Dictionary<string,FunnelClass> Index=All.ToDictionary(x=>x.Key);public static FunnelClass Get(string key){return Index[key];}
  public static string Label(FunnelGroup g){switch(g){case FunnelGroup.Research:return "Só pesquisa";case FunnelGroup.Data:return "Dados insuficientes";case FunnelGroup.Market:return "Reprovados no mercado";case FunnelGroup.Contract:return "Reprovados no contrato";case FunnelGroup.Audit:return "Auditoria incompleta";case FunnelGroup.Confirmation:return "Confirmação do mercado";case FunnelGroup.Setup:return "Estratégia e preço";case FunnelGroup.Wallet:return "Risco da carteira";case FunnelGroup.Ongoing:return "Já na carteira ou na fila";default:return "Aprovados agora";}}
  // The class of one engine reason.
  public static string Of(string reason,Token t){
   if(reason==null)return "elegivel";if(reason.StartsWith("Nenhum perfil: ",StringComparison.Ordinal))reason=reason.Substring(15);Func<string,bool> at=x=>reason.StartsWith(x,StringComparison.Ordinal);
   if(at("Cotacao: Curva Four.meme"))return "curva";if(at("Cotacao: ")&&reason.EndsWith("(somente pesquisa)",StringComparison.Ordinal))return "pool";if(at("Cotacao: aguardando fonte")||at("Cotacao: divergencia"))return "cotacao";
   if(at("Cotacao")||at("Volume 5m nao")||at("Momentum: dados")||at("Market cap nao")||at("Idade do pool nao"))return "dados";
   if(at("Liquidez abaixo"))return "liquidez";if(at("Volume 5m abaixo"))return "volume";if(at("Momentum nao"))return "momentum";if(at("Oportunidade"))return "oportunidade";if(at("Market cap"))return "mc";if(at("Pool jovem")||at("Pool acima"))return "idade";
   if(at("Alerta critico")||at("Impostos acima"))return "seguranca";if(at("Aguardando auditoria GoPlus")||at("Falha de fonte GoPlus"))return "goplus";if(at("Permissoes")||at("Impostos nao"))return "permissoes";
   if(at("Distribuicao"))return "distribuicao";if(at("Concentracao acima"))return DataTrace.CreatorContradiction(t)&&!(t.EffectiveTop>TokenMetrics.TopLimit)?"contradicao":"concentracao";if(at("Concentracao em contratos"))return "concentracao";if(at("Divergencia"))return "contradicao";
   if(at("Aguardando confirmacao do contrato"))return "rpc";if(at("Candles")||at("Falha de fonte GeckoTerminal")||at("Aguardando candles"))return "grafico";if(at("Estrutura grafica")||at("Corpos muito"))return "grafico_nao";
   if(at("Aguardando evidencias BSC")||at("Falha de fonte RPC BSC")||at("Amostra BSC")||at("Vinculos creator")||at("Sobreposicao creator")||at("Concentracao de destinatarios")||at("Padrao repetido"))return "transferencias";
   if(at("Sem setup"))return "setup";if(at("Custo ida/volta"))return "custos";return "risco";
  }
 }
 public sealed class FunnelRow {public Token Token;public FunnelClass Class;public string Reason;public List<Blocker> Known=new List<Blocker>();
  // Reason and First = what the engine answered. Gate = the class of that answer alone, also for a token that is already held or in the queue.
  // Deciding = the other rule that put the token in its class, when the first one was only waiting for a data that would not change the result.
  public FunnelClass Gate;public Blocker Deciding;public bool Tradable;public HolderStatus Holder;
  public string First{get{return Known.Count>0?Known[0].Shown:Reason==null?"Nenhuma regra bloqueia agora":Names.Human(Reason);}}
  public string Why{get{return Class.Group==FunnelGroup.Ongoing?Class.Help:Deciding!=null?Deciding.Shown:Reason==null?Class.Help:"A primeira regra";}}}
 public sealed class Funnel {
  public string Wallet;public DateTime At;public int Cycle;public readonly List<FunnelRow> Rows=new List<FunnelRow>();public int Total{get{return Rows.Count;}}
  public int Count(string key){return Rows.Count(r=>r.Class.Key==key);}
  public int Count(FunnelGroup g){return Rows.Count(r=>r.Class.Group==g);}
  // Same test as the "Negociação" indicator: pool, price and liquidity above zero, recent quote and a sale that is possible and can be calculated.
  public int Tradable{get{return Rows.Count(r=>r.Tradable);}}
 }

 // Why the on-chain reading of the holders of this token is done, waiting or not needed.
 public enum HolderStage {Running,Scheduled,WaitingLimit,WaitingAudit,Unavailable,Waived,Rejected,Insufficient,Contradictory,Done}
 public sealed class HolderStatus {
  public HolderStage Stage;public string Detail;public HolderStatus(HolderStage stage,string detail){Stage=stage;Detail=detail;}
  public string Label{get{switch(Stage){case HolderStage.Running:return "Em processamento";case HolderStage.Scheduled:return "Agendada";case HolderStage.WaitingLimit:return "Aguardando limite da API";case HolderStage.WaitingAudit:return "Aguardando auditoria base";case HolderStage.Unavailable:return "Indisponível";case HolderStage.Waived:return "Dispensada: já reprovado antes";case HolderStage.Rejected:return "Contrato reprovado";case HolderStage.Insufficient:return "Dados insuficientes";case HolderStage.Contradictory:return "Dados contraditórios";default:return "Concluída";}}}
 }

 public partial class MainForm {
  // Every rule that blocks this token now, in the order the engine applies them, for the wallet in view.
  internal List<Blocker> KnownBlockers(Token t,bool wallet=true){
   var list=new List<Blocker>();if(wallet&&storageFault)list.Add(new Blocker{Stage=GateStage.Wallet,Kind=BlockKind.Rejection,Text="Armazenamento bloqueado"});var p=ActiveProfile(t);bool shared=(overrideMode??ChosenMode())==PortfolioRules.Shared;
   if(!shared||limits.Best(t)==null)list.AddRange(Blockers.Market(p,limits.Profiles[p.Name],t,shared?"Nenhum perfil: ":""));
   list.AddRange(Blockers.Contract(t,(double)agentTop.Value,(double)agentDev.Value));Action<GateStage,string> one=(stage,reason)=>{if(reason!=null)list.Add(new Blocker{Stage=stage,Kind=Blockers.KindOf(reason),Text=reason});};
   one(GateStage.Contract,PaperProfile.RpcWait(t));one(GateStage.Confirmation,ChartGate(t));one(GateStage.Confirmation,BscGate(t));one(GateStage.Setup,string.IsNullOrEmpty(Strategy(t))?"Sem setup da estrategia selecionada":null);
   if(!EvidenceResearch.CostsFit((double)amount.Value,(double)gas.Value,(double)fee.Value,(double)slip.Value,t.EffectiveBuyTax,t.EffectiveSellTax,t.Liquidity,(double)autoSL.Value))one(GateStage.Setup,"Custo ida/volta >= stop ou cotacao incompleta");
   one(GateStage.Setup,MultiEvidence.QuoteGate(t));if(!wallet)return list;
   if(!Timely(t,45))one(GateStage.Wallet,"Preço antigo para entrada");one(GateStage.Wallet,RiskStop());if(Suspect(t.Address))one(GateStage.Wallet,"Liquidez suspeita");if(PortfolioRules.Already(book,t.Address))one(GateStage.Wallet,"Ja operado neste livro");if(book.Positions.Count>=MaxPositions(BookName()))one(GateStage.Wallet,"Limite de posicoes");if(book.Cash<(double)amount.Value)one(GateStage.Wallet,"Saldo virtual insuficiente");
   return list;
  }
  // The decision comes from the engine; the lists only explain it. A token that waits for data and is already known to fail another
  // contract rule is counted in the failure, because the missing answer would not change the result.
  internal Funnel BuildFunnel(string wallet){
   var f=new Funnel{Wallet=wallet,At=DateTime.UtcNow,Cycle=completedCycles};TokenMetrics.TopLimit=(double)agentTop.Value;TokenMetrics.DevLimit=(double)agentDev.Value;
   ViewBook(wallet,()=>{
    PendingPaper queued,watching;queues.TryGetValue(wallet,out queued);watches.TryGetValue(wallet,out watching);var held=new HashSet<string>(book.Positions.Select(p=>p.Address??""),StringComparer.OrdinalIgnoreCase);
    foreach(var t in tokens.Values){
     var r=new FunnelRow{Token=t,Tradable=DataTrace.Untradable(t)==null};f.Rows.Add(r);
     r.Reason=storageFault?MarketReject(t)??Reject(t):Reject(t);string key=FunnelClass.Of(r.Reason,t);var group=FunnelClass.Get(key).Group;if(r.Reason!=null)r.Known=KnownBlockers(t,!storageFault);
     if(group==FunnelGroup.Audit){var known=r.Known.FirstOrDefault(b=>b.Stage==GateStage.Contract&&(b.Kind==BlockKind.Rejection||b.Kind==BlockKind.Contradiction));if(known!=null){r.Deciding=known;key=FunnelClass.Of(known.Text,t);if(known.Kind==BlockKind.Rejection&&FunnelClass.Get(key).Group!=FunnelGroup.Contract)key="seguranca";}}
     r.Class=r.Gate=FunnelClass.Get(key);
     if(held.Contains(t.Address))r.Class=FunnelClass.Get("posicao");else if(queued!=null&&queued.Address==t.Address)r.Class=FunnelClass.Get("fila");else if(watching!=null&&watching.Address==t.Address)r.Class=FunnelClass.Get("confirmando");
    }
   });return f;
  }

  // The picture of the end of a cycle. The tokens are copied, so what happens later does not change it.
  readonly Dictionary<string,Funnel> cycleFunnels=new Dictionary<string,Funnel>();
  Funnel CloseFunnel(string wallet){var f=BuildFunnel(wallet);foreach(var r in f.Rows){if(r.Gate.Group!=FunnelGroup.Research)r.Holder=HolderState(r.Token);r.Token=r.Token.Copy();}cycleFunnels[wallet]=f;return f;}

  string holderRunning;
  internal HolderStatus HolderState(Token t){
   var h=t.HolderVerified;var now=DateTime.UtcNow;string key=EvidenceKey(t);DateTime last;bool tried=holderAttempts.TryGetValue(key,out last);string next=tried?now-last>=TimeSpan.FromSeconds(150)?"no próximo ciclo":"a partir das "+last.AddSeconds(150).ToLocalTime().ToString("HH:mm:ss"):"no próximo ciclo";
   if(holderRunning!=null&&holderRunning==key)return new HolderStatus(HolderStage.Running,"Conferindo os saldos na BNB Chain agora");
   var wrong=DataTrace.Contradictions(t).FirstOrDefault(c=>c.Key=="creator");
   if(h!=null&&h.Fresh(t))return wrong!=null?new HolderStatus(HolderStage.Contradictory,wrong.Text+". Entrada bloqueada"):new HolderStatus(HolderStage.Done,"Top 10 com "+Fmt.Pct(h.Top)+" no bloco "+DataTrace.Block(h.Block)+", "+Fmt.Ago(h.Seen));
   if(!AnyProfileMarket(t)){string market=null;foreach(var name in ActiveBookNames().Take(1))ViewBook(name,()=>market=MarketPrefilter(t));market=Names.Human(market??"filtro de mercado");if(market.StartsWith("Nenhum perfil: ",StringComparison.Ordinal))market=market.Substring(15);return new HolderStatus(HolderStage.Waived,"Parou antes: "+market+". Consultar os holders gastaria o limite da API sem mudar a decisão");}
   if(!t.RecentSecurity)return new HolderStatus(HolderStage.WaitingAudit,string.IsNullOrEmpty(t.SecurityIssue)?"A leitura começa depois da resposta do GoPlus":"GoPlus falhou: "+t.SecurityIssue);
   string alert=TokenMetrics.ContractIssue(t);if(alert.Length>0)return new HolderStatus(HolderStage.Rejected,"Alerta no contrato: "+alert+". A leitura de holders não mudaria a decisão");
   if(t.EffectiveBuyTax>5||t.EffectiveSellTax>5||t.EffectiveBuyTax<0||t.EffectiveSellTax<0)return new HolderStatus(HolderStage.Rejected,"Imposto de "+Fmt.Pct(t.EffectiveBuyTax)+" na compra e "+Fmt.Pct(t.EffectiveSellTax)+" na venda, limite 5%");
   if(wrong!=null)return new HolderStatus(HolderStage.Contradictory,wrong.Text+". Entrada bloqueada até o GoPlus atualizar a leitura, consultada de novo a cada 5 min");
   if(t.Dev>(double)agentDev.Value)return new HolderStatus(HolderStage.Rejected,"Criador com "+Fmt.Pct(t.Dev)+", limite "+Fmt.Pct((double)agentDev.Value)+". Conhecer o top 10 não mudaria a decisão");
   var missing=PaperProfile.Missing(t).ToList();if(!t.EffectiveBuyTax.HasValue||!t.EffectiveSellTax.HasValue)missing.Add("impostos");if(!t.Dev.HasValue)missing.Add("saldo do criador");if(!PublicApi.IsAddress(t.Creator))missing.Add("endereço do criador");
   if(missing.Count>0)return new HolderStatus(HolderStage.Insufficient,"O GoPlus respondeu sem "+string.Join(", ",missing));
   if(h!=null&&h.State=="ND / divergencia"&&now-h.Seen<TimeSpan.FromMinutes(5))return h.Issue!=null&&h.Issue.IndexOf("diverge",StringComparison.OrdinalIgnoreCase)>=0?new HolderStatus(HolderStage.Contradictory,h.Issue+". Nova tentativa "+next):new HolderStatus(HolderStage.Unavailable,h.Issue+". Nova tentativa "+next);
   if(!PublicApi.HoneyReady(true))return new HolderStatus(HolderStage.WaitingLimit,"O Honeypot.is está em pausa depois de falhas seguidas");
   return new HolderStatus(HolderStage.Scheduled,"Uma leitura por ciclo, por ordem de prioridade. Esta entra "+next);
  }
 }
}
