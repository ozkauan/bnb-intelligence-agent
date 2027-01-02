using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace BNBIntelligence {
 // Order matters: it is also the order of the "agent decision" sort.
 public enum AgentState {Bought,Queued,Watching,Eligible,Suspect,WaitingAudit,MissingData,Rejected,Paused}
 public enum Nature {Confirmed,Reported,Estimate,Indication,Stale,Missing}

 // What the lists show about one token. The token object belongs to the engine; nothing here writes to it.
 public sealed class TokenView {
  public AssetKey Market;public TokenView InScope(AssetKey k){var v=(TokenView)MemberwiseClone();v.Market=k;v.Key=k.ToString();return v;}
  public Token T;public string Key,Address,Reason="",Strategy;public AgentState State;public bool Favorite,Followed,Tracked;
  public DateTime FlashUntil;public bool FlashUp,Gone;
  public string Symbol{get{return string.IsNullOrWhiteSpace(T.Symbol)?"Sem ticker":T.Symbol.Trim();}}
  public string Name{get{return (Market==null?"":NetScope.Title(Market.Chain)+" · ")+(T.Name??"").Trim();}}
  public static string Label(AgentState s){
   switch(s){case AgentState.Bought:return "Comprado";case AgentState.Queued:return "Em fila";case AgentState.Watching:return "Em observação";case AgentState.Eligible:return "Elegível";case AgentState.Suspect:return "Liquidez suspeita";case AgentState.WaitingAudit:return "Aguardando auditoria";case AgentState.MissingData:return "Dados insuficientes";case AgentState.Rejected:return "Rejeitado";default:return "Sem avaliação";}
  }
  public static Color Tint(AgentState s){
   switch(s){case AgentState.Bought:return Theme.Green;case AgentState.Queued:return Theme.Focus;case AgentState.Watching:return Theme.Cyan;case AgentState.Eligible:return Theme.Green;case AgentState.Suspect:return Theme.Red;case AgentState.WaitingAudit:case AgentState.MissingData:return Theme.Amber;case AgentState.Rejected:return Theme.Text2;default:return Theme.Text3;}
  }
  public static string Icon(AgentState s){
   switch(s){case AgentState.Bought:return "wallet";case AgentState.Queued:return "clock";case AgentState.Watching:return "eye";case AgentState.Eligible:return "check";case AgentState.Suspect:return "triangle-alert";case AgentState.WaitingAudit:return "shield-question";case AgentState.MissingData:return "circle-help";case AgentState.Rejected:return "x";default:return "pause";}
  }
 }

 public sealed class Reading {
  public string Text=Fmt.None,Source="ND",Why;public Color Tint=Theme.Text3;public Nature Nature=Nature.Missing;public DateTime Seen;
  public Reading(){}
  public Reading(string text,Color tint,Nature nature,string source,DateTime seen,string why=null){Text=text;Tint=tint;Nature=nature;Source=source;Seen=seen;Why=why;}
  public static string Label(Nature n){
   switch(n){case Nature.Confirmed:return "Confirmado na BNB Chain";case Nature.Reported:return "Reportado pela fonte";case Nature.Estimate:return "Estimativa";case Nature.Indication:return "Indício, não é prova";case Nature.Stale:return "Desatualizado";default:return "Indisponível";}
  }
 }
 public sealed class TokenMetric {public string Key,Icon,Label,Meaning,How;public Func<Token,Reading> Read;
  public Tip Explain(Token t){
   var r=Read(t);var tip=new Tip(Label+"  "+r.Text,Meaning).Row("Cálculo",How).Row("Fonte",r.Source).Row("Consulta",r.Seen==DateTime.MinValue?"Sem consulta":Fmt.Ago(r.Seen)).Row("Confiança",Reading.Label(r.Nature),r.Nature==Nature.Missing||r.Nature==Nature.Stale?Theme.Amber:(Color?)null);
   return r.Why==null?tip:tip.Row("Atenção",r.Why,r.Tint);
  }
 }

 // Colors of the metrics: purple with its reason in the explanation is a risk above a limit, yellow is something still missing, gray is an old reading.
 // A value inside the limits is neutral, never green: the absence of an alert is not a sign of safety.
 public static class TokenMetrics {
  public static double TopLimit=45,DevLimit=10; // copies of the agent's limits, only to color the badges
  static readonly Reading Nothing=new Reading();
  // A security reading older than 5 minutes is shown as stale, the same age the engine stops accepting it.
  static Reading Security(Token t,double? value,double limit,string what){
   if(!Fmt.Known(value))return Nothing;bool fresh=t.RecentSecurity,high=value>limit;
   return new Reading(Fmt.Pct(value),!fresh?Theme.Text3:high?Theme.Purple:Theme.Text2,fresh?Nature.Reported:Nature.Stale,"GoPlus",t.SecuritySeen,high?what+" acima do limite de "+Fmt.Pct(limit)+" usado pelo agente":null);
  }
  static Reading Top(Token t){
   var rpc=t.HolderVerified!=null&&t.HolderVerified.Fresh(t);var r=Security(t,t.EffectiveTop,TopLimit,"Concentração");if(!rpc||r==Nothing)return r;
   return new Reading(r.Text,t.EffectiveTop>TopLimit?Theme.Purple:Theme.Text2,Nature.Confirmed,MultiEvidence.TopSource(t),t.HolderVerified.Seen,r.Why);
  }
  static Reading Bundle(Token t){
   if(t.Bundle.HasValue)return new Reading(Fmt.Pct(t.Bundle),t.Bundle>20?Theme.Purple:Theme.Text2,Nature.Estimate,"Informado por você",DateTime.MinValue,"Valor manual, não verificado");
   if(t.ChainSeen==DateTime.MinValue||!t.PeakBlockShare.HasValue)return Nothing;
   return new Reading(Fmt.Pct(t.PeakBlockShare,0),!t.RecentChain?Theme.Text3:t.PeakBlockRecipients>=8&&t.PeakBlockShare>=50?Theme.Purple:Theme.Text2,t.RecentChain?Nature.Indication:Nature.Stale,"Eventos Transfer, RPC BNB",t.ChainSeen,t.PeakBlockRecipients>=8&&t.PeakBlockShare>=50?"Muitos destinos no mesmo bloco":null);
  }
  static Reading Insider(Token t){
   if(t.Insider.HasValue)return new Reading(Fmt.Pct(t.Insider),t.Insider>20?Theme.Purple:Theme.Text2,Nature.Estimate,"Informado por você",DateTime.MinValue,"Valor manual, não verificado");
   if(t.ChainSeen==DateTime.MinValue||!t.CreatorOverlap.HasValue)return Nothing;
   return new Reading(Fmt.Pct(t.CreatorOverlap,0),!t.RecentChain?Theme.Text3:t.CreatorOverlap>=25?Theme.Purple:Theme.Text2,t.RecentChain?Nature.Indication:Nature.Stale,"Eventos Transfer, RPC BNB",t.ChainSeen,t.CreatorOverlap>=25?"Criador e compradores compartilham destinos":null);
  }
  static Reading Tax(Token t){
   var b=t.EffectiveBuyTax;var s=t.EffectiveSellTax;if(!b.HasValue&&!s.HasValue)return Nothing;bool both=b.HasValue&&s.HasValue,high=b>5||s>5;
   return new Reading(Fmt.Pct(b)+"/"+Fmt.Pct(s),high?Theme.Purple:both?Theme.Text2:Theme.Amber,Nature.Reported,t.RecentAlt?"GoPlus e Honeypot.is":"GoPlus",t.RecentAlt&&t.AltSeen>t.SecuritySeen?t.AltSeen:t.SecuritySeen,high?"Acima de 5%: o agente não compra":both?null:"Falta uma das taxas");
  }
  static Reading Contract(Token t){
   if(t.Blocked||t.Mint==1||t.Blacklist==1||!string.IsNullOrEmpty(t.OwnerRisks))return new Reading("Alerta",Theme.Purple,Nature.Reported,t.AltCritical&&t.SameAltPair?"Honeypot.is":"GoPlus e RPC",t.SecuritySeen,ContractIssue(t));
   if(t.SecuritySeen==DateTime.MinValue)return Nothing;if(!t.RecentSecurity)return new Reading("Antigo",Theme.Text3,Nature.Stale,"GoPlus",t.SecuritySeen);
   string wait=PaperProfile.KnownGate(t);if(wait!=null&&(PaperProfile.Missing(t).Length>0||!string.IsNullOrEmpty(t.OwnerMissing)))return new Reading("Parcial",Theme.Amber,Nature.Reported,"GoPlus",t.SecuritySeen,wait);
   bool rpc=PaperProfile.RpcWait(t)==null;return new Reading("Sem alerta",Theme.Text2,rpc?Nature.Confirmed:Nature.Reported,rpc?"GoPlus e RPC":"GoPlus",t.SecuritySeen,"Ausência de alerta não é garantia de segurança");
  }
  public static string ContractIssue(Token t){
   var list=new List<string>();if(t.EffectiveHoney==1)list.Add("honeypot");if(t.CannotSell==1)list.Add("venda bloqueada");if(t.Mint==1)list.Add("mint");if(t.Blacklist==1)list.Add("blacklist");if(t.SellTax>=50||t.SameAltPair&&t.AltSellTax>=50)list.Add("imposto de venda de 50% ou mais");
   if(t.Permission!=null&&t.Permission.Fresh(t)&&t.Permission.Paused==true)list.Add("contrato pausado");if(t.SameAltPair&&t.AltCritical)list.Add("alerta crítico no Honeypot.is");if(!string.IsNullOrEmpty(t.OwnerRisks))list.Add("poderes do dono: "+t.OwnerRisks);return string.Join(", ",list);
  }
  static Reading Lp(Token t){return !t.LP.HasValue?Nothing:new Reading(Fmt.Pct(t.LP,0),!t.RecentSecurity?Theme.Text3:Theme.Text2,t.RecentSecurity?Nature.Reported:Nature.Stale,"GoPlus",t.SecuritySeen,"Percentual reportado, prazo de bloqueio não verificado");}
  static Reading Quote(Token t,string text,Color tint){return text==Fmt.None?Nothing:new Reading(text,tint,DateTime.UtcNow-t.Seen<TimeSpan.FromMinutes(2)?Nature.Reported:Nature.Stale,t.Source??"DEX Screener",t.Seen);}
  static Reading Narrative(Token t){return !t.NarrativeScore.HasValue?Nothing:new Reading(Fmt.Score(t.NarrativeScore),Theme.Text2,Nature.Estimate,"Cálculo local",t.Seen,"Atividade local, não mede viralidade");}

  public static readonly TokenMetric[] All={
   new TokenMetric{Key="holders",Icon="users",Label="Holders",Meaning="Quantidade de endereços que possuem o token.",How="Número informado pela fonte",Read=t=>!t.Holders.HasValue?Nothing:new Reading(Fmt.Count(t.Holders),Theme.Text2,t.RecentSecurity?Nature.Reported:Nature.Stale,"GoPlus",t.SecuritySeen)},
   new TokenMetric{Key="trades",Icon="arrow-up-down",Label="Compras / vendas",Meaning="Negócios nos últimos 5 minutos. São transações, não pessoas.",How="Compras e vendas do par em 5 min",Read=t=>!t.Buys.HasValue||!t.Sells.HasValue?Nothing:Quote(t,Fmt.Count(t.Buys)+"/"+Fmt.Count(t.Sells),Theme.Text2)},
   new TokenMetric{Key="crescimento",Icon="activity",Label="Volume entre consultas",Meaning="Mudança do volume de 5 min desde uma leitura anterior.",How="Volume atual contra leitura de 25 s a 5 min atrás",Read=t=>!t.VolumeGrowth.HasValue?Nothing:new Reading(Fmt.Change(t.VolumeGrowth),t.VolumeGrowth>0?Theme.Green:Theme.Red,Nature.Estimate,"Cálculo local",t.Seen)},
   new TokenMetric{Key="top",Icon="user",Label="Top holders",Meaning="Parte da oferta com os maiores endereços comuns, sem contratos.",How="Maior valor entre GoPlus e saldos lidos no RPC",Read=Top},
   new TokenMetric{Key="dev",Icon="chef-hat",Label="Desenvolvedor",Meaning="Parte da oferta que ainda está com o criador do token.",How="Saldo do criador sobre a oferta",Read=t=>Security(t,t.Dev,DevLimit,"Saldo do criador")},
   new TokenMetric{Key="bundle",Icon="package",Label="Indício de bundle",Meaning="Destinos que receberam o token no mesmo bloco. Compras juntas podem ser coincidência.",How="Destinos do bloco mais cheio sobre os destinos da amostra",Read=Bundle},
   new TokenMetric{Key="insider",Icon="eye",Label="Indício de insider",Meaning="Coincidência entre quem recebeu do criador e quem recebeu do pool.",How="Destinos em comum na amostra de cerca de 5 min",Read=Insider},
   new TokenMetric{Key="imposto",Icon="percent",Label="Impostos",Meaning="Taxa cobrada pelo contrato na compra e na venda.",How="Maior taxa entre as fontes que responderam",Read=Tax},
   new TokenMetric{Key="contrato",Icon="shield-check",Label="Contrato",Meaning="Honeypot, mint, blacklist, bloqueio de venda e poderes do dono.",How="Alerta quando qualquer fonte sinaliza",Read=Contract},
   new TokenMetric{Key="lp",Icon="lock",Label="LP bloqueada",Meaning="Parte da liquidez que a fonte informa como bloqueada.",How="Número informado pela fonte",Read=Lp},
   new TokenMetric{Key="narrativa",Icon="newspaper",Label="Narrativa",Meaning="Atividade do tema do token dentro do radar.",How="Volume do tema, volume do token e crescimento",Read=Narrative},
   new TokenMetric{Key="cobertura",Icon="layers",Label="Cobertura dos dados",Meaning="Quantos dos dados críticos foram recebidos. Um dado presente pode estar antigo ou contradizer outro.",How="Campos críticos recebidos sobre os que se aplicam ao token",Read=t=>{double? c=DataTrace.Coverage(t);return new Reading(Fmt.Pct(c,0),c>=60?Theme.Text2:Theme.Amber,Nature.Estimate,"Cálculo local",t.Seen,"Mostra presença, não qualidade nem segurança");}}};
  public static readonly string[] Defaults={"holders","trades","top","dev","bundle","insider","imposto","contrato","lp"};
  public static readonly string[] Activity={"holders","trades","crescimento"};
  static readonly Dictionary<string,TokenMetric> Index=All.ToDictionary(m=>m.Key);
  public static bool Known(string key){return key!=null&&Index.ContainsKey(key);}
  public static TokenMetric Get(string key){return Index[key];}

  public static Color RiskTint(double? risk){return !risk.HasValue?Theme.Text3:risk>=35?Theme.Purple:Theme.Text;}
  public static Color ScoreTint(double score){return score>=35?Theme.Text:Theme.Text2;}
  public static Tip Opportunity(Token t){return new Tip("Oportunidade  "+Fmt.Score(t.Opportunity)+" / 100","Nota de atividade do mercado. Maior é melhor. Não é probabilidade de lucro.").Row("Cálculo","Liquidez, volume, variação, fluxo comprador e crescimento").Row("Fonte","Cálculo local com dados do DEX Screener").Row("Consulta",Fmt.Ago(t.Seen)).Row("Confiança",Reading.Label(Nature.Estimate));}
  public static Tip Risk(Token t){return new Tip("Risco  "+Fmt.Score(t.Risk)+" / 100","Nota de risco do contrato e da distribuição. Maior é pior. ND quando falta auditoria recente.").Row("Cálculo","Alertas, holders, criador, impostos, liquidez e blocos").Row("Fonte","Cálculo local com GoPlus, Honeypot.is e RPC").Row("Consulta",t.SecuritySeen==DateTime.MinValue?"Sem auditoria":Fmt.Ago(t.SecuritySeen)).Row("Confiança",Reading.Label(t.Risk.HasValue?Nature.Estimate:Nature.Missing));}
 }
}
