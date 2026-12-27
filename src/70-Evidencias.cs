using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // What one source answered, kept exactly as it was received, before any conversion. Immutable after the answer.
 public sealed class SourceAnswer {
  public readonly string Source;public readonly DateTime Seen;readonly Dictionary<string,string> fields;
  public SourceAnswer(string source,DateTime seen,Dictionary<string,string> values){Source=source;Seen=seen;fields=values;}
  // null = the source did not send this field. An empty text means that it sent the field with nothing in it.
  public string Get(string key){string v;return fields.TryGetValue(key,out v)?v:null;}
  public override string ToString(){return string.Join("; ",fields.Select(x=>x.Key+"="+(x.Value==null?"ausente":x.Value.Length==0?"vazio":x.Value)));}
 }

 public enum EvidenceState {Verified,Reported,Divergent,Stale,Invalid,Unavailable,NotAsked}
 // One critical field with its whole path: source, value received, value used, time, block, state and reason.
 public sealed class FieldEvidence {
  public string Key,Group,Metric,Source,Received,Value,Block,Reason;public DateTime Seen;public int Minutes;public EvidenceState State;
  public bool Has{get{return State!=EvidenceState.Unavailable&&State!=EvidenceState.NotAsked;}}
  public bool Valid{get{return State==EvidenceState.Verified||State==EvidenceState.Reported||State==EvidenceState.Stale;}}
  public static string Label(EvidenceState s){switch(s){case EvidenceState.Verified:return "Verificado";case EvidenceState.Reported:return "Informado";case EvidenceState.Divergent:return "Divergente";case EvidenceState.Stale:return "Antigo";case EvidenceState.Invalid:return "Inválido";case EvidenceState.Unavailable:return "Indisponível";default:return "Não consultado";}}
 }
 // Two readings of the same fact. Agree = null when one of them is missing, so there is nothing to compare.
 public sealed class SourcePair {public string Fact,A,B,Left,Right,Rule;public bool? Agree;}
 public sealed class Contradiction {public string Key,Text;public Contradiction(string key,string text){Key=key;Text=text;}}

 public enum Mood {Good,Warn,Bad,Unknown}
 public sealed class Indicator {
  public string Name,Text,Formula,Detail;public double? Percent;public Mood Mood;
  public Indicator(string name,string text,double? percent,Mood mood,string formula,string detail){Name=name;Text=text;Percent=percent;Mood=mood;Formula=formula;Detail=detail;}
 }

 // Reads the fields the engine already has. It never asks a source and never changes a decision.
 public static class DataTrace {
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
  static string Raw(double? v){return v.HasValue?v.Value.ToString("R",Inv):null;}
  static string Raw(int? v){return v.HasValue?v.Value.ToString(Inv):null;}
  static bool Rpc(Token t){return t.HolderVerified!=null&&t.HolderVerified.Fresh(t);}
  static bool Asked(Token t){return t.SecuritySeen!=DateTime.MinValue||!string.IsNullOrEmpty(t.SecurityIssue);}
  public static bool Trading(Token t){return PoolIdentity.Executable(t)||t.Buys>=3;}

  // Facts that cannot be true at the same time. GoPlus describes some new tokens as they were at birth: creator with everything and one or two holders.
  // The block of the entry stays exactly as it was: a contradiction is a reason to distrust the reading, never a reason to approve.
  public static List<Contradiction> Contradictions(Token t){
   var list=new List<Contradiction>();if(t==null||t.SecuritySeen==DateTime.MinValue)return list;
   if(t.Dev<0||t.Dev>100)list.Add(new Contradiction("creator","GoPlus informou o criador com "+Fmt.Pct(t.Dev)+", fora de 0 a 100%"));
   else if(t.Dev>=99.9&&Trading(t))list.Add(new Contradiction("creator","GoPlus informa o criador com "+Fmt.Pct(t.Dev)+" da oferta, mas "+(PoolIdentity.Executable(t)?"há um pool com "+Fmt.Usd(t.Liquidity)+" de liquidez":Fmt.Count(t.Buys)+" compras em 5 min")+". A leitura parece ser do nascimento do token"));
   if(Rpc(t)&&t.Dev.HasValue&&t.HolderVerified.CreatorBalance.HasValue&&Math.Abs(t.Dev.Value-t.HolderVerified.CreatorBalance.Value)>2)list.Add(new Contradiction("creator","GoPlus informa o criador com "+Fmt.Pct(t.Dev)+" e o saldo lido na BNB Chain é "+Fmt.Pct(t.HolderVerified.CreatorBalance)+", bloco "+Block(t.HolderVerified.Block)));
   if(t.Holders.HasValue&&t.Holders<=2&&(t.Buys>=10||Rpc(t)&&t.HolderVerified.EOAs>=10))list.Add(new Contradiction("holders","GoPlus informa "+t.Holders+(t.Holders==1?" holder":" holders")+", mas "+(Rpc(t)&&t.HolderVerified.EOAs>=10?t.HolderVerified.EOAs+" carteiras com saldo foram lidas na BNB Chain":Fmt.Count(t.Buys)+" compras aconteceram em 5 min")));
   return list;
  }
  public static string Block(string hex){long n;return hex!=null&&hex.StartsWith("0x",StringComparison.Ordinal)&&long.TryParse(hex.Substring(2),NumberStyles.HexNumber,Inv,out n)?n.ToString("#,0",Inv).Replace(',','.'):string.IsNullOrEmpty(hex)?null:hex;}
  public static bool CreatorContradiction(Token t){return Contradictions(t).Any(c=>c.Key=="creator");}

  // The critical fields: the ones a rule of the engine reads. Chart, transfers and second quote exist only for a pool that can be traded.
  public static List<FieldEvidence> Fields(Token t){
   var list=new List<FieldEvidence>();if(t==null)return list;var now=DateTime.UtcNow;
   Action<string,string,string,string,string,string,DateTime,int,bool,bool,string> add=(key,group,metric,source,received,value,seen,minutes,has,tried,reason)=>{
    var state=has?(now-seen<TimeSpan.FromMinutes(minutes)?EvidenceState.Reported:EvidenceState.Stale):tried?EvidenceState.Unavailable:EvidenceState.NotAsked;
    list.Add(new FieldEvidence{Key=key,Group=group,Metric=metric,Source=source,Received=received,Value=has?value:null,Seen=seen,Minutes=minutes,State=state,Reason=state==EvidenceState.Stale?"Passou da validade de "+minutes+" min":has?null:reason});};
   string dex=string.IsNullOrEmpty(t.Source)?"DEX Screener":t.Source.Replace(" (publico)","");Action<string,string,string,string,bool> market=(key,metric,received,value,has)=>add(key,"Mercado",metric,dex,received,value,t.Seen,2,has,t.Seen!=DateTime.MinValue,"A fonte não enviou este campo");
   market("preco","Preço",Raw(t.Price),Fmt.Price(t.Price),t.Price.HasValue);market("mc","Market cap",Raw(t.MC),Fmt.Full(t.MC),t.MC.HasValue);market("liquidez","Liquidez",Raw(t.Liquidity),Fmt.Full(t.Liquidity),t.Liquidity.HasValue);market("volume","Volume 5 min",Raw(t.Volume),Fmt.Full(t.Volume),t.Volume.HasValue);market("variacao","Variação 5 min",Raw(t.Change),Fmt.Change(t.Change),t.Change.HasValue);
   market("negocios","Compras e vendas",t.Buys.HasValue&&t.Sells.HasValue?Raw(t.Buys)+" / "+Raw(t.Sells):null,Fmt.Count(t.Buys)+" / "+Fmt.Count(t.Sells),t.Buys.HasValue&&t.Sells.HasValue);market("idade","Idade do pool",Raw(t.Age),Fmt.Age(t.Age),t.Age.HasValue);
   bool asked=Asked(t);string down=string.IsNullOrEmpty(t.SecurityIssue)?asked?"A fonte não enviou este campo":"GoPlus ainda não foi consultado":"GoPlus não respondeu: "+t.SecurityIssue;Func<string,string> raw=k=>t.GoPlus==null?null:t.GoPlus.Get(k);
   Action<string,string,string,string,string,bool> safe=(key,group,metric,field,value,has)=>add(key,group,metric,"GoPlus",raw(field),value,t.SecuritySeen,5,has,asked,down);Func<int?,string> flag=x=>x==1?"Sinalizado":"Não sinalizado";
   safe("honeypot","Contrato","Honeypot","is_honeypot",flag(t.Honey),t.Honey.HasValue);safe("venda","Contrato","Bloqueio de venda","cannot_sell_all",flag(t.CannotSell),t.CannotSell.HasValue);safe("mint","Contrato","Mint","is_mintable",flag(t.Mint),t.Mint.HasValue);safe("blacklist","Contrato","Blacklist","is_blacklisted",flag(t.Blacklist),t.Blacklist.HasValue);
   safe("dono","Contrato","Poderes do dono","owner",string.IsNullOrEmpty(t.OwnerRisks)?"Nenhum informado":t.OwnerRisks,t.SecuritySeen!=DateTime.MinValue&&(string.IsNullOrEmpty(t.OwnerMissing)||!string.IsNullOrEmpty(t.OwnerRisks)));if(!string.IsNullOrEmpty(t.OwnerMissing)&&list.Last().State==EvidenceState.Unavailable&&string.IsNullOrEmpty(t.SecurityIssue))list.Last().Reason="Sem resposta para "+t.OwnerMissing;
   Action<string,string,double?,double?,double?,string> tax=(key,metric,go,alt,used,field)=>{bool other=!go.HasValue&&alt.HasValue;add(key,"Contrato",metric,other?"Honeypot.is":alt.HasValue&&t.RecentAlt?"GoPlus e Honeypot.is":"GoPlus",other?Raw(alt)+"%":raw(field),Fmt.Pct(used??go??alt),other?t.AltSeen:t.SecuritySeen,5,go.HasValue||alt.HasValue,asked||t.AltSeen!=DateTime.MinValue,down);};
   tax("taxa_compra","Imposto de compra",t.BuyTax,t.SameAltPair?t.AltBuyTax:null,t.EffectiveBuyTax,"buy_tax");tax("taxa_venda","Imposto de venda",t.SellTax,t.SameAltPair?t.AltSellTax:null,t.EffectiveSellTax,"sell_tax");
   var pm=t.Permission;bool answered=pm!=null&&(pm.HasCode||pm.NoCode);add("rpc","Contrato","Contrato lido no RPC","RPC BNB",answered?pm.HasCode?"bytecode presente":"0x":null,answered?pm.HasCode?"Contrato encontrado":"Endereço sem contrato":null,pm==null?DateTime.MinValue:pm.Seen,5,answered,pm!=null,pm==null?"Só é lido depois que a auditoria base passa":"Sem resposta: "+pm.Issue);if(pm!=null)list.Last().Block=Block(pm.Block);
   var h=t.HolderVerified;bool rpc=Rpc(t);bool topRpc=!t.Top.HasValue&&rpc;
   add("top","Distribuição","Top 10 carteiras",MultiEvidence.TopSource(t)=="ND"?"GoPlus":MultiEvidence.TopSource(t),topRpc?Raw(h.Top)+"%":raw("holders"),Fmt.Pct(t.EffectiveTop??t.Top),topRpc?h.Seen:t.SecuritySeen,5,t.Top.HasValue||rpc,asked,!string.IsNullOrEmpty(t.SecurityIssue)||!asked?down:"GoPlus não listou 10 carteiras comuns"+(h==null?"":" e a leitura na BNB Chain falhou: "+h.Issue));if(rpc)list.Last().Block=Block(h.Block);
   safe("criador","Distribuição","Saldo do criador","creator_percent",Fmt.Pct(t.Dev),t.Dev.HasValue);if(rpc)list.Last().Block=Block(h.Block);safe("holders","Distribuição","Quantidade de holders","holder_count",Fmt.Count(t.Holders),t.Holders.HasValue);
   if(PoolIdentity.Executable(t)){
    bool bars=t.CandleCount>0&&string.Equals(t.ChartPair,t.Pair,StringComparison.OrdinalIgnoreCase);add("grafico","Confirmações","Candles de 1 min","GeckoTerminal",bars?t.CandleCount.ToString(Inv):null,t.CandleCount+" candles, "+t.Structure,t.ChartSeen,5,bars&&t.CandleCount>=12,!string.IsNullOrEmpty(t.ChartEvidence),string.IsNullOrEmpty(t.ChartEvidence)?"Consultado depois da auditoria do contrato":Names.Human(t.ChartEvidence));
    add("transferencias","Confirmações","Transferências recentes","RPC BNB",Raw(t.TransferEvents),t.TransferEvents+" transferências, "+t.RecentRecipients+" destinos",t.ChainSeen,5,t.TransferEvents.HasValue&&t.RecentRecipients.HasValue&&t.ChainSeen!=DateTime.MinValue,!string.IsNullOrEmpty(t.ChainEvidence),string.IsNullOrEmpty(t.ChainEvidence)?"Consultado depois da auditoria do contrato":Names.Human(t.ChainEvidence));
    var q=t.ConfirmedPrice;add("segunda","Confirmações","Segunda cotação","GeckoTerminal",q==null?null:Raw(q.Secondary),q==null?null:Fmt.Price(q.Secondary),q==null?DateTime.MinValue:q.Seen,2,q!=null&&q.Secondary.HasValue,q!=null,q==null?"Só é pedida quando todo o resto passa":"Sem resposta da segunda fonte");
   }
   Judge(t,list);return list;
  }
  static void Judge(Token t,List<FieldEvidence> list){
   var by=list.ToDictionary(x=>x.Key);Action<string,EvidenceState,string> set=(key,state,why)=>{FieldEvidence f;if(!by.TryGetValue(key,out f)||!f.Has)return;f.State=state;f.Reason=why;};
   if(t.Price.HasValue&&!(t.Price>0))set("preco",EvidenceState.Invalid,"Preço zero ou negativo");else if(t.Price.HasValue&&t.Liquidity<=0)set("preco",EvidenceState.Invalid,"O pool está sem liquidez: não há como negociar por este preço");
   if(t.Liquidity<0)set("liquidez",EvidenceState.Invalid,"Valor negativo");if(t.MC<=0)set("mc",EvidenceState.Invalid,"Valor zero ou negativo");if(t.Age<0)set("idade",EvidenceState.Invalid,"Data de criação no futuro");if(t.Volume<0)set("volume",EvidenceState.Invalid,"Valor negativo");
   if(t.EffectiveBuyTax<0||t.EffectiveBuyTax>100)set("taxa_compra",EvidenceState.Invalid,"Fora de 0 a 100%");if(t.EffectiveSellTax<0||t.EffectiveSellTax>100)set("taxa_venda",EvidenceState.Invalid,"Fora de 0 a 100%");
   foreach(var p in Pairs(t)){
    if(p.Agree==null)continue;string key=p.Fact=="Honeypot"?"honeypot":p.Fact=="Imposto de compra"?"taxa_compra":p.Fact=="Imposto de venda"?"taxa_venda":p.Fact=="Preço"?"segunda":p.Fact=="Top 10 carteiras"?"top":p.Fact=="Saldo do criador"?"criador":null;if(key==null)continue;
    if(p.Agree==false)set(key,EvidenceState.Divergent,p.A+" "+p.Left+", "+p.B+" "+p.Right+". "+p.Rule);else if(by.ContainsKey(key)&&by[key].State==EvidenceState.Reported)set(key,EvidenceState.Verified,"Confirmado por duas fontes: "+p.A+" "+p.Left+", "+p.B+" "+p.Right);
   }
   if(by["rpc"].State==EvidenceState.Reported)set("rpc",EvidenceState.Verified,"Lido direto na BNB Chain");
   if(Rpc(t)&&!t.Top.HasValue)set("top",EvidenceState.Verified,"Saldos conferidos um a um na BNB Chain");
   var wrong=Contradictions(t);foreach(var c in wrong)set(c.Key=="creator"?"criador":"holders",t.Dev<0||t.Dev>100?EvidenceState.Invalid:EvidenceState.Divergent,c.Text);
   // The same answer carries both numbers. When its holder count is impossible, its creator share cannot be trusted either.
   if(wrong.Any(c=>c.Key=="holders")&&!wrong.Any(c=>c.Key=="creator"))set("criador",EvidenceState.Divergent,"Veio na mesma leitura que informou "+t.Holders+(t.Holders==1?" holder":" holders")+", que contradiz o movimento do token");
  }
  // Only readings that are still within their validity are compared.
  public static List<SourcePair> Pairs(Token t){
   var list=new List<SourcePair>();if(t==null)return list;bool rpc=Rpc(t),alt=t.RecentAlt,go=t.RecentSecurity;
   Action<string,string,double?,string,double?,Func<double,double,bool>,Func<double?,string>,string> add=(fact,a,x,b,y,same,text,rule)=>list.Add(new SourcePair{Fact=fact,A=a,B=b,Left=text(x),Right=text(y),Rule=rule,Agree=x.HasValue&&y.HasValue?(bool?)same(x.Value,y.Value):null});
   Func<double?,string> pct=v=>Fmt.Pct(v),yes=v=>!v.HasValue?Fmt.None:v>0?"sinalizado":"não sinalizado";
   add("Honeypot","GoPlus",go?(double?)t.Honey:null,"Honeypot.is",alt?(double?)t.AltHoney:null,(x,y)=>x==y,yes,"A resposta deve ser a mesma");
   add("Imposto de compra","GoPlus",go?t.BuyTax:null,"Honeypot.is",alt?t.AltBuyTax:null,(x,y)=>Math.Abs(x-y)<=1,pct,"Diferença aceita: 1 ponto. O motor usa o maior");
   add("Imposto de venda","GoPlus",go?t.SellTax:null,"Honeypot.is",alt?t.AltSellTax:null,(x,y)=>Math.Abs(x-y)<=1,pct,"Diferença aceita: 1 ponto. O motor usa o maior");
   add("Top 10 carteiras",t.Top.HasValue?"GoPlus":"Honeypot.is",t.Top.HasValue?go?t.Top:null:rpc?t.HolderVerified.ProviderTop:null,"RPC BNB",rpc?t.HolderVerified.Top:null,(x,y)=>Math.Abs(x-y)<=5,pct,"Diferença aceita: 5 pontos. O motor usa o maior");
   add("Saldo do criador","GoPlus",go?t.Dev:null,"RPC BNB",rpc?t.HolderVerified.CreatorBalance:null,(x,y)=>Math.Abs(x-y)<=2,pct,"Diferença aceita: 2 pontos. Acima disso a entrada fica bloqueada");
   var q=t.ConfirmedPrice;bool second=q!=null&&q.Recent(t);
   add("Preço","DEX Screener",second?q.Primary:null,"GeckoTerminal",second?q.Secondary:null,(x,y)=>y>0&&Math.Abs(x/y-1)<=.15,v=>Fmt.Price(v),"Diferença aceita: 15%");
   add("Liquidez","DEX Screener",second?q.PrimaryLiq:null,"GeckoTerminal",second?q.SecondaryLiq:null,(x,y)=>y>0&&x/y>=.5&&x/y<=2,v=>Fmt.Usd(v),"Uma não pode passar do dobro da outra");
   bool? listed=go&&t.SecurityFields!=null?t.SecurityFields.Contains("proxy=1")?true:t.SecurityFields.Contains("proxy=0")?(bool?)false:null:null;var pm=t.Permission;bool read=pm!=null&&pm.Fresh(t)&&pm.HasCode;
   add("Proxy","GoPlus",listed.HasValue?(double?)(listed.Value?1:0):null,"RPC BNB",read?(double?)(pm.Proxy?1:0):null,(x,y)=>x==y,yes,"A resposta deve ser a mesma");
   return list;
  }

  static Mood Level(double? percent,double good,double warn){return !percent.HasValue?Mood.Unknown:percent>=good?Mood.Good:percent>=warn?Mood.Warn:Mood.Bad;}
  static string List(IEnumerable<string> names){var a=names.ToArray();return a.Length==0?"nenhum":string.Join(", ",a);}
  // Seven answers to seven different questions. None of them is added to another and none is a note of safety.
  public static double? Coverage(Token t){var f=Fields(t);return f.Count==0?(double?)null:100.0*f.Count(x=>x.Has)/f.Count;}
  public static Indicator[] Indicators(Token t,IList<Blocker> blockers){
   var f=Fields(t);int all=f.Count,has=f.Count(x=>x.Has),valid=f.Count(x=>x.Valid);double? cover=all==0?(double?)null:100.0*has/all,quality=has==0?(double?)null:100.0*valid/has;
   var missing=f.Where(x=>!x.Has).Select(x=>x.Metric+" ("+FieldEvidence.Label(x.State).ToLowerInvariant()+")");var bad=f.Where(x=>x.Has&&!x.Valid).Select(x=>x.Metric+": "+x.Reason);
   var groups=f.Where(x=>x.Seen!=DateTime.MinValue).GroupBy(x=>x.Source+x.Minutes).Select(g=>new{g.First().Source,Fresh=DateTime.UtcNow-g.Max(x=>x.Seen)<TimeSpan.FromMinutes(g.First().Minutes),Seen=g.Max(x=>x.Seen),Limit=g.First().Minutes}).ToArray();int fresh=groups.Count(g=>g.Fresh);double? age=groups.Length==0?(double?)null:100.0*fresh/groups.Length;
   var pairs=Pairs(t).Where(p=>p.Agree.HasValue).ToArray();int agree=pairs.Count(p=>p.Agree==true),wrong=Contradictions(t).Count(c=>c.Key=="holders"||!pairs.Any(p=>p.Fact=="Saldo do criador"&&p.Agree==false));int compared=pairs.Length+wrong;double? match=compared==0?(double?)null:100.0*agree/compared;
   var differ=pairs.Where(p=>p.Agree==false).Select(p=>p.Fact+": "+p.A+" "+p.Left+", "+p.B+" "+p.Right).Concat(Contradictions(t).Select(c=>c.Text)).Distinct();
   var contract=f.Where(x=>x.Group=="Contrato").ToArray();int answered=contract.Count(x=>x.Has&&x.State!=EvidenceState.Stale);string alert=TokenMetrics.ContractIssue(t);var reject=blockers.Where(b=>b.Stage==GateStage.Contract&&b.Kind==BlockKind.Rejection).ToArray();
   bool odd=CreatorContradiction(t),torn=odd||blockers.Any(b=>b.Stage==GateStage.Contract&&b.Kind==BlockKind.Contradiction);string trade=Untradable(t);var first=blockers.FirstOrDefault();
   return new[]{
    new Indicator("Cobertura",has+" de "+all,cover,Level(cover,90,60),"Campos críticos recebidos ÷ campos críticos que se aplicam ao token ("+all+"). Conta a presença, mesmo que o dado seja antigo ou ruim.","Faltam: "+List(missing)),
    new Indicator("Qualidade",has==0?"sem dados":valid+" de "+has,quality,Level(quality,100,85),"Campos recebidos sem erro nem contradição ÷ campos recebidos ("+has+").","Com problema: "+List(bad)),
    new Indicator("Atualidade",groups.Length==0?"sem consulta":fresh+" de "+groups.Length,age,Level(age,100,60),"Consultas dentro da validade ÷ consultas já feitas ("+groups.Length+"). Validade: 2 min para cotações, 5 min para auditorias.",groups.Length==0?"Nenhuma fonte respondeu ainda":string.Join(". ",groups.Select(g=>g.Source+" "+Fmt.Ago(g.Seen)+(g.Fresh?"":", vencida")))),
    new Indicator("Consistência",compared==0?"sem segunda fonte":agree+" de "+compared,match,compared==0?Mood.Unknown:agree==compared?Mood.Good:Mood.Bad,"Comparações em que as fontes concordam ÷ comparações possíveis agora ("+compared+").",compared==0?"Nenhum dado tem duas leituras recentes para comparar":"Divergências: "+List(differ)),
    new Indicator("Segurança do contrato",alert.Length>0||reject.Length>0?"reprovado":torn?"contraditória":answered==contract.Length?"sem alerta":"incompleta",null,alert.Length>0||reject.Length>0||torn?Mood.Bad:answered==contract.Length?Mood.Good:Mood.Warn,answered+" de "+contract.Length+" verificações do contrato respondidas e recentes. Ausência de alerta não garante segurança.",alert.Length>0?alert:reject.Length>0?string.Join(". ",reject.Select(b=>b.Shown)):torn?string.Join(". ",blockers.Where(b=>b.Stage==GateStage.Contract&&b.Kind==BlockKind.Contradiction).Select(b=>b.Shown).Concat(odd?Contradictions(t).Where(c=>c.Key=="creator").Select(c=>c.Text):new string[0]).Distinct()):"Sem resposta recente: "+List(contract.Where(x=>!x.Has||x.State==EvidenceState.Stale).Select(x=>x.Metric))),
    new Indicator("Negociação",trade==null?"possível":"impossível",null,trade==null?Mood.Good:Mood.Bad,"Precisa de pool negociável, preço e liquidez maiores que zero, cotação com menos de 2 min e venda não bloqueada.",trade??"O simulador consegue calcular compra e venda agora"),
    new Indicator("Elegibilidade",first==null?"elegível":first.Kind==BlockKind.Pending||first.Kind==BlockKind.Source?"pendente":"não elegível",null,first==null?Mood.Good:first.Kind==BlockKind.Pending||first.Kind==BlockKind.Source?Mood.Warn:Mood.Bad,"Decisão do motor, sem nota: todas as regras precisam passar, na ordem em que são aplicadas.",first==null?"Todas as regras passaram agora":string.Join(". ",blockers.Take(4).Select(b=>b.Shown))+(blockers.Count>4?". Mais "+(blockers.Count-4):""))};
  }
  public static string Untradable(Token t){
   if(!PoolIdentity.Executable(t))return PoolIdentity.Kind(t)=="Curva Four.meme"?"Ainda na curva do Four.meme, sem pool na DEX":t.Liquidity<=0?"Pool com liquidez zero":PoolIdentity.Kind(t)=="Pool ID 32 bytes"?"Pool sem endereço próprio (Uniswap v4), só pesquisa":"Sem pool ou liquidez identificados";
   if(!ObservationResearch.MarketQuote(t))return "Preço ou liquidez não verificável";if(DateTime.UtcNow-t.Seen>=TimeSpan.FromMinutes(2))return "Cotação com mais de 2 min";
   if(t.EffectiveHoney==1)return "Honeypot: a venda é bloqueada";if(t.CannotSell==1)return "O contrato impede vender todo o saldo";return !t.EffectiveSellTax.HasValue?"Imposto de venda desconhecido: a saída não pode ser calculada":null;
  }
 }
}
