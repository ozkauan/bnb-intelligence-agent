using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // ---- Data for a future model. Nothing here trains, scores or decides anything: no gate, queue, purchase or sale reads these records.
 // A sample is what the program knew at one moment. What happened later goes to another record, so the two can never be confused.
 public enum FieldKind {Observed,Computed,Estimated} // told by a source or read on chain; arithmetic over what was told; a heuristic of this program
 // One question to one source. Seen = when the program received the answer. MinValue = no answer. Tried = it was asked.
 public sealed class FieldOrigin {public string Source,Issue;public DateTime Seen;public bool Tried;}
 public sealed class LearnField {
  public string Name,Group,Unit,About;public FieldKind Kind;public Func<Token,object> Get;
  public LearnField(string group,string name,FieldKind kind,string unit,string about,Func<Token,object> get){Group=group;Name=name;Kind=kind;Unit=unit;About=about;Get=get;}
  public static string Label(FieldKind k){return k==FieldKind.Observed?"observado":k==FieldKind.Computed?"calculado":"estimado";}
 }
 // The answer of one wallet to the token, at that moment.
 public sealed class LearnChoice {public string Wallet,Decision,Reason,Setup,Position;}
 public sealed class LearnCosts {public double Amount,Gas,Fee,Slip,TakeProfit,Stop;}

 public static class LearnSchema {
  // S1. A field that is added, removed or that changes its meaning needs a new version. Records keep the version in which they were written.
  public const string Version="S2",Chain="bsc";
  public const string Sample="amostra",Outcome="resultado",Coverage="cobertura"; // types of event in the journal of the learning data
  // Why a value is not there. An absent value is never written as zero.
  public const string NotAsked="não consultado",NotSent="a fonte não enviou",Failed="a consulta falhou",Late="chegou depois do momento",Invalid="valor inválido";
  static object D(double? v){return v;}
  static object I(int? v){return v;}
  static object S(string v){return string.IsNullOrEmpty(v)?null:v;}
  static double? Share(double? v){return v>=0&&v<=100?v:v.HasValue?double.NaN:(double?)null;} // NaN = the source answered something impossible
  static bool Bars(Token t){return string.Equals(t.ChartPair,t.Pair,StringComparison.OrdinalIgnoreCase);}
  static double? Away(double? level,double? price){return level>0&&price>0?(double?)((price.Value/level.Value-1)*100):null;}
  public static readonly LearnField[] Fields=Build();
  static LearnField[] Build(){
   var l=new List<LearnField>();FieldKind o=FieldKind.Observed,c=FieldKind.Computed,e=FieldKind.Estimated;
   Action<string,string,FieldKind,string,string,Func<Token,object>> f=(group,name,kind,unit,about,get)=>l.Add(new LearnField(group,name,kind,unit,about,get));
   f("mercado","preco",o,"US$","Preço informado",t=>D(t.Price));f("mercado","market_cap",o,"US$","Market cap informado",t=>D(t.MC));f("mercado","liquidez",o,"US$","Liquidez informada do pool",t=>D(t.Liquidity));f("mercado","volume_5m",o,"US$","Volume em 5 min",t=>D(t.Volume));
   f("mercado","compras_5m",o,"negócios","Compras em 5 min. Não são compradores distintos",t=>D(t.Buys));f("mercado","vendas_5m",o,"negócios","Vendas em 5 min informadas pela fonte",t=>D(t.Sells));f("mercado","variacao_5m",o,"%","Variação do preço em 5 min",t=>D(t.Change));f("mercado","idade_pool",c,"min","Idade do pool pela data de criação informada",t=>D(t.Age<0?double.NaN:t.Age));
   f("mercado","crescimento_volume",c,"%","Volume atual contra uma leitura de 25 s a 5 min antes",t=>D(t.VolumeGrowth));f("mercado","oportunidade",e,"0 a 100","Nota de oportunidade do agente",t=>t.Opportunity);
   f("contrato","honeypot",o,"0 ou 1","Compra sem venda possível",t=>I(t.Honey));f("contrato","bloqueio_venda",o,"0 ou 1","O contrato impede vender tudo",t=>I(t.CannotSell));f("contrato","mint",o,"0 ou 1","Pode criar mais tokens",t=>I(t.Mint));f("contrato","blacklist",o,"0 ou 1","Pode bloquear carteiras",t=>I(t.Blacklist));
   f("contrato","imposto_compra",o,"%","Imposto de compra",t=>D(Share(t.BuyTax)));f("contrato","imposto_venda",o,"%","Imposto de venda",t=>D(Share(t.SellTax)));f("contrato","holders",o,"carteiras","Quantidade informada de holders",t=>I(t.Holders));f("contrato","top10",o,"%","Soma das 10 maiores carteiras comuns",t=>D(Share(t.Top)));f("contrato","criador",o,"%","Parte da oferta com o criador",t=>D(t.Dev.HasValue&&!t.KnownDev.HasValue?double.NaN:t.Dev));
   f("contrato","lp_informada",o,"%","LP marcada como bloqueada pela GoPlus. É declaração, não prova na blockchain",t=>D(Share(t.LP)));f("contrato","poderes_dono",o,"texto","Poderes do dono sinalizados",t=>t.SecuritySeen==DateTime.MinValue||!string.IsNullOrEmpty(t.OwnerMissing)&&string.IsNullOrEmpty(t.OwnerRisks)?null:string.IsNullOrEmpty(t.OwnerRisks)?"nenhum informado":t.OwnerRisks);
   f("simulacao","honeypot_simulado",o,"0 ou 1","Honeypot em simulação independente",t=>I(t.SameAltPair?t.AltHoney:null));f("simulacao","imposto_compra_simulado",o,"%","Imposto de compra simulado",t=>D(Share(t.SameAltPair?t.AltBuyTax:null)));f("simulacao","imposto_venda_simulado",o,"%","Imposto de venda simulado",t=>D(Share(t.SameAltPair?t.AltSellTax:null)));
   f("holders_rpc","top10_rpc",o,"%","Soma das 10 maiores carteiras comuns, saldos lidos na blockchain",t=>D(t.HolderVerified==null?null:Share(t.HolderVerified.Top)));f("holders_rpc","contratos_rpc",o,"%","Parte com contratos não classificados",t=>D(t.HolderVerified==null?null:Share(t.HolderVerified.OtherContracts)));f("holders_rpc","queima_rpc",o,"%","Parte em endereços de queima",t=>D(t.HolderVerified==null?null:Share(t.HolderVerified.Burn)));f("holders_rpc","criador_rpc",o,"%","Parte com o criador, lida na blockchain",t=>D(t.HolderVerified==null?null:Share(t.HolderVerified.CreatorBalance)));
   f("permissoes","contrato_existe",o,"0 ou 1","O endereço tem código",t=>t.Permission==null||!t.Permission.HasCode&&!t.Permission.NoCode?null:(object)(t.Permission.HasCode?1:0));f("permissoes","pausado",o,"0 ou 1","Transferências pausadas",t=>t.Permission==null||!t.Permission.Paused.HasValue?null:(object)(t.Permission.Paused.Value?1:0));f("permissoes","proxy",o,"0 ou 1","O código pode ser trocado",t=>t.Permission==null||!t.Permission.HasCode?null:(object)(t.Permission.Proxy?1:0));
   f("grafico","candles",o,"velas","Velas de 1 min recebidas",t=>Bars(t)&&t.CandleCount>0?(object)t.CandleCount:null);f("grafico","estrutura",e,"texto","Leitura da estrutura gráfica",t=>Bars(t)&&t.Structure!="ND"?S(t.Structure):null);f("grafico","momentum_volume",c,"razão","Volume das 6 últimas velas contra as 6 anteriores",t=>D(Bars(t)?t.VolumeRatio:null));f("grafico","retracao_fib",e,"0 a 1","Retração do último movimento",t=>D(Bars(t)?t.FibRetracement:null));f("grafico","uniformidade",c,"0 a 1","Variação do tamanho das velas",t=>D(Bars(t)?t.Uniformity:null));
   f("grafico","acima_suporte",e,"%","Distância do preço ao suporte",t=>D(Bars(t)?Away(t.Support,t.Price):null));f("grafico","acima_resistencia",e,"%","Distância do preço à resistência",t=>D(Bars(t)?Away(t.Resistance,t.Price):null));
   f("cadeia","transferencias",o,"eventos","Transferências na amostra recente. Não são vendas",t=>I(t.TransferEvents));f("cadeia","destinos",o,"carteiras","Destinos distintos na amostra",t=>I(t.RecentRecipients));f("cadeia","pico_bloco",c,"%","Parte dos destinos no bloco mais cheio",t=>D(t.PeakBlockShare));f("cadeia","destinos_repetidos",c,"%","Destinos que aparecem mais de uma vez",t=>D(t.RepeatedRecipientShare));f("cadeia","tx_varios_destinos",o,"transações","Transações com vários destinos",t=>I(t.MultiRecipientTx));f("cadeia","destinos_do_criador",c,"%","Destinos que receberam do criador",t=>D(t.CreatorOverlap));
   f("migracao","migrado",o,"0 ou 1","Migração do Four.meme lida no contrato",t=>t.Migrated.HasValue?(object)(t.Migrated.Value?1:0):null);
   f("narrativa","narrativa",e,"texto","Grupo tirado do nome ou da descrição",t=>S(t.Narrative));f("narrativa","nota_narrativa",e,"0 a 100","Força do grupo no mercado. Não prova que alguém fala dele",t=>D(t.NarrativeScore));
   f("segunda_fonte","diferenca_preco",c,"%","Preço da segunda fonte contra a primeira",t=>D(t.ConfirmedPrice==null||!(t.ConfirmedPrice.Primary>0)||!(t.ConfirmedPrice.Secondary>0)?null:(t.ConfirmedPrice.Secondary/t.ConfirmedPrice.Primary-1)*100));f("segunda_fonte","diferenca_liquidez",c,"%","Liquidez da segunda fonte contra a primeira",t=>D(t.ConfirmedPrice==null||!(t.ConfirmedPrice.PrimaryLiq>0)||!(t.ConfirmedPrice.SecondaryLiq>=0)?null:(t.ConfirmedPrice.SecondaryLiq/t.ConfirmedPrice.PrimaryLiq-1)*100));
   f("qualidade","campos_recebidos",c,"%","Campos críticos que alguma fonte respondeu",t=>D(DataTrace.Coverage(t)));f("qualidade","contradicoes",c,"casos","Leituras que não combinam entre si",t=>t.SecuritySeen==DateTime.MinValue?null:(object)DataTrace.Contradictions(t).Count);f("qualidade","mesma_cotacao",c,"s","Tempo em que a fonte repete o mesmo conteúdo",t=>t.FirstSeen==DateTime.MinValue?null:(object)Math.Round((t.Seen-t.FirstSeen).TotalSeconds,1));f("qualidade","idade_cache",o,"s","Idade no cache HTTP, quando a resposta diz",t=>D(t.CacheAge));
   return l.ToArray();
  }
  public static readonly string[] Groups=Fields.Select(f=>f.Group).Distinct().ToArray();
  // Who answered each group and when the answer arrived. The time of the group is the time of all its fields.
  public static FieldOrigin Origin(string group,Token t){
   Func<string,DateTime,bool,string,FieldOrigin> at=(source,seen,tried,issue)=>new FieldOrigin{Source=source,Seen=seen,Tried=tried||seen!=DateTime.MinValue,Issue=string.IsNullOrEmpty(issue)?null:issue};
   var h=t.HolderVerified;var p=t.Permission;var q=t.ConfirmedPrice;
   switch(group){
    case "mercado":case "qualidade":return at(EvidenceOrigin.Of(t)??t.Source,t.Seen,true,null);
    case "contrato":return at("GoPlus",t.SecuritySeen,!string.IsNullOrEmpty(t.SecurityIssue),t.SecurityIssue);
    case "simulacao":return at("Honeypot.is",t.SameAltPair?t.AltSeen:DateTime.MinValue,!string.IsNullOrEmpty(t.AltIssue),t.AltIssue);
    case "holders_rpc":return at("Honeypot.is e RPC BNB",h!=null&&ObservationResearch.SamePair(h.Pair,h.Dex,t)?h.Seen:DateTime.MinValue,h!=null,h==null||h.State=="Verificado"?null:h.Issue);
    case "permissoes":return at("RPC BNB",p==null?DateTime.MinValue:p.Seen,p!=null,p==null||p.HasCode||p.NoCode?null:p.Issue);
    case "grafico":return at("GeckoTerminal",Bars(t)?t.ChartSeen:DateTime.MinValue,!string.IsNullOrEmpty(t.ChartEvidence),Bars(t)&&t.CandleCount>0?null:t.ChartEvidence);
    case "cadeia":return at("RPC BNB",t.ChainSeen,!string.IsNullOrEmpty(t.ChainEvidence),null);
    case "migracao":return at("RPC BNB",t.MigrationSeen,!string.IsNullOrEmpty(t.MigrationEvidence),null);
    case "narrativa":return at(t.ManualSource==null?"Regras do programa":"Informada pela pessoa",t.Seen,true,null);
    case "segunda_fonte":return at("GeckoTerminal",q==null?DateTime.MinValue:q.Seen,q!=null,null);
    default:return at(null,DateTime.MinValue,false,null);
   }
  }
 }

 public static class LearnSample {
  public const string Refused="rejeicao",Approved="decisao",Bought="entrada";
  public static readonly string[] Moments={Refused,Approved,Bought};
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
  // Values that no comparison may use. Text and whole numbers pass as they are.
  static bool Bad(object v){return v is double&&(double.IsNaN((double)v)||double.IsInfinity((double)v));}
  // Everything known about the token at the moment, field by field. A group that arrived after the moment is left out whole: that is what keeps the future out.
  // The computer clock is the reference of both times, so a clock that went back can only take values away, never let a later one in.
  public static Dictionary<string,object> Of(Token t,DateTime moment,string kind,string opportunity,bool first,IEnumerable<LearnChoice> choices,LearnCosts costs,IEnumerable<StudyReading> others=null){
   var values=new Dictionary<string,object>();var absent=new Dictionary<string,List<string>>();var groups=new Dictionary<string,object>();
   Action<string,string> lack=(name,why)=>{List<string> l;if(!absent.TryGetValue(why,out l))absent[why]=l=new List<string>();l.Add(name);};
   foreach(var g in LearnSchema.Fields.GroupBy(f=>f.Group)){
    var from=LearnSchema.Origin(g.Key,t);bool answered=from.Seen!=DateTime.MinValue,late=answered&&from.Seen>moment;if(answered&&!late)groups[g.Key]=new object[]{from.Source,History.Text(from.Seen)};
    foreach(var f in g){
     if(late){lack(f.Name,LearnSchema.Late);continue;}object v=answered?f.Get(t):null;if(v==null)lack(f.Name,!from.Tried?LearnSchema.NotAsked:from.Issue!=null?LearnSchema.Failed:LearnSchema.NotSent);else if(Bad(v))lack(f.Name,LearnSchema.Invalid);else values[f.Name]=v;
    }
   }
   // The indicators of the other studies come from the board, with their own absences. There is no fixed list, so a new one enters without a new schema.
   var more=(others??new StudyReading[0]).Where(r=>r.KnownAt<=moment).Select(r=>{var d=new Dictionary<string,object>();Action<string,object> put=(k,v)=>{if(v!=null)d[k]=v;};put("nome",r.Key);put("estado",r.StateName);if(r.Has){put("valor",r.Value);put("texto",r.Text);}put("fonte",r.Source);put("conhecido",History.Text(r.KnownAt));put("bloco",r.Block);if(r.BlockAt.HasValue)put("bloco_utc",History.Text(r.BlockAt.Value));put("cobertura",r.Coverage);if(r.Has)put("confianca",r.TrustName);put("limite",r.Limits);put("motivo",r.Why);put("regras",r.Rules);return (object)d;}).ToArray();
   return new Dictionary<string,object>{{"esquema",LearnSchema.Version},{"momento",kind},{"oportunidade",opportunity},{"primeira",first},{"rede",LearnSchema.Chain},{"ca",(t.Address??"").ToLowerInvariant()},{"par",(t.Pair??"").ToLowerInvariant()},{"dex",t.Dex},{"token",t.Symbol},{"criador",PublicApi.IsAddress(t.Creator)?t.Creator.ToLowerInvariant():null},
    {"cotacao_utc",History.Text(t.Seen)},{"relogio_atraso_s",Clock()},{"carteiras",choices.Select(c=>(object)new Dictionary<string,object>{{"carteira",c.Wallet},{"decisao",c.Decision},{"motivo",c.Reason},{"filtro",c.Reason==null?null:Rejections.Filter(c.Reason)},{"tipo",c.Reason==null?null:ObservationResearch.Category(c.Reason)},{"setup",c.Setup},{"posicao",c.Position}}).ToArray()},
    {"custos",costs==null?null:new Dictionary<string,object>{{"valor",costs.Amount},{"gas",costs.Gas},{"taxa",costs.Fee},{"desvio",costs.Slip},{"alvo",costs.TakeProfit},{"stop",costs.Stop},{"imposto_compra_usado",t.EffectiveBuyTax},{"imposto_venda_usado",t.EffectiveSellTax},{"alerta",Rejections.Alerted(t)}}},{"valores",values},{"faltam",absent.ToDictionary(x=>x.Key,x=>(object)x.Value.ToArray())},{"grupos",groups},{"estudos",more}};
  }
  static object Clock(){var b=WorldClock.Behind();return b.HasValue?(object)Math.Round(b.Value,1):null;}
  // The same fact gives the same id, so a restart in the middle of a writing cannot store it twice.
  public static string Id(string kind,string pool,DateTime moment){return History.Hash("amostra|"+kind+"|"+pool+"|"+(moment.Ticks/10000).ToString(Inv));}
 }
}
