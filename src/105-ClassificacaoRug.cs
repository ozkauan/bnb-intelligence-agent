using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // Why a token looks like a rug pull, in three lists that never mix: what was read on the chain, what is only a suspicion, and what is not known.
 // It is a description for study. It blocks nothing, and "no known sign" is not "safe".
 public sealed class RugView {public string Class;public List<string> Evidence=new List<string>(),Suspicions=new List<string>(),Missing=new List<string>(),Favor=new List<string>();}
 public static class RugRisk {
  public const string Rules="rug-2",Collapsed="colapso confirmado",Movable="liquidez pode ser retirada",Suspect="suspeito",Quiet="sem sinal conhecido",Blind="dados insuficientes";
  static string N(double? v){return v.HasValue?v.Value.ToString("0.#",CultureInfo.GetCultureInfo("pt-BR")):"ND";}
  static readonly string[][] Needed={new[]{"lp_livre_pct","quem controla a LP"},new[]{"lp_criador_pct","parte do criador na LP"},new[]{"vendas_reais_n","vendas reais no pool"},new[]{"criador_colapsos_n","histórico do criador"}};
  // Only what was already known at the moment of the readings given. The caller chooses the moment with ReadingBoard.At.
  public static RugView Judge(IEnumerable<StudyReading> known,DateTime moment){
   var v=new RugView();var all=known.GroupBy(i=>i.Key).ToDictionary(g=>g.Key,g=>g.Last());
   Func<string,StudyReading> get=k=>{StudyReading i;return all.TryGetValue(k,out i)&&i.Has?i:null;};
   // The number only counts as evidence when it was read on the chain. The same number from a source or an estimate is a suspicion.
   Action<string,Func<double,bool>,Func<double,string>> sign=(k,bad,say)=>{var i=get(k);if(i==null||!i.Value.HasValue||!bad(i.Value.Value))return;(i.State==ReadingState.Proven?v.Evidence:v.Suspicions).Add(say(i.Value.Value)+(i.State==ReadingState.Declared?" (declarado por "+i.Source+")":""));};
   // What one operator saw is a suspicion. Two that agree are evidence, and the class only changes with them.
   var fall=get("liquidez_colapso");var done=get("colapso_confirmado_utc");var back=get("colapso_recuperado_utc");bool sure=fall!=null&&fall.State==ReadingState.Proven&&fall.Operators>=2,returned=back!=null&&(done==null||back.KnownAt>=done.KnownAt),gone=sure&&fall.Text==CollapseCase.Confirmed&&!returned;
   if(sure&&(fall.Text==CollapseCase.Confirmed||fall.Text==CollapseCase.Strong))v.Evidence.Add(fall.Text+" por dois operadores: "+fall.Source);else if(done!=null)v.Evidence.Add("colapso confirmado antes, em "+done.Text);
   if(returned&&done!=null)v.Suspicions.Add("a fonte mostrou a liquidez de volta depois do colapso");
   if(fall!=null&&!sure){string t=fall.Text;if(t==CollapseCase.OneFell||t==CollapseCase.Partial)v.Suspicions.Add("queda de liquidez vista por um só operador, sem confirmação");else if(t==CollapseCase.Split)v.Suspicions.Add("dois operadores discordam sobre a liquidez");else if(t==CollapseCase.Unclear)v.Suspicions.Add("alerta de liquidez sem conclusão");}
   int before=v.Evidence.Count;sign("lp_livre_pct",x=>x>=50,x=>N(x)+"% da LP em carteiras que podem retirá-la");bool free=v.Evidence.Count>before;
   before=v.Evidence.Count;sign("lp_removida_pct",x=>x>=20,x=>N(x)+"% da LP já foi retirada");bool taken=v.Evidence.Count>before;
   sign("lp_criador_pct",x=>x>=20,x=>"criador ou carteira ligada tem "+N(x)+"% da LP");var owner=get("lp_maior_dono_pct");if(owner!=null&&owner.Value>=50){string say="um só dono com "+N(owner.Value)+"% da LP ("+(owner.Limits??"tipo não verificado")+")";(owner.State==ReadingState.Proven&&owner.Limits=="carteira"?v.Evidence:v.Suspicions).Add(say);}
   var unlock=get("lp_desbloqueio_utc");DateTime end;if(unlock!=null&&DateTime.TryParse(unlock.Text,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out end)&&end-moment<TimeSpan.FromHours(24))v.Evidence.Add("bloqueio de LP vence em menos de 24 horas");
   Action<string,Func<double,bool>,Func<double,string>> hint=(k,bad,say)=>{var i=get(k);if(i!=null&&i.Value.HasValue&&bad(i.Value.Value))v.Suspicions.Add(say(i.Value.Value));};
   hint("lp_contrato_desconhecido_pct",x=>x>=20,x=>N(x)+"% da LP em contrato que ninguém identificou");
   var said=get("lp_bloqueada_declarada_pct");var kept=get("lp_bloqueada_pct");var burned=get("lp_queimada_pct");if(said!=null&&said.Value<50&&kept==null)v.Suspicions.Add("a GoPlus declara só "+N(said.Value)+"% da LP bloqueada");
   if(said!=null&&kept!=null&&burned!=null&&said.Value-kept.Value-burned.Value>20)v.Suspicions.Add("a GoPlus declara "+N(said.Value)+"% bloqueada, e a cadeia mostra "+N(kept.Value+burned.Value)+"%");
   var sells=get("vendas_reais_n");var buys=get("compras_reais_n");bool counted=sells!=null&&sells.State==ReadingState.Proven&&!(sells.Coverage<1);if(counted&&buys!=null&&sells.Value==0&&buys.Value>=5)v.Suspicions.Add(N(buys.Value)+" compras e nenhuma venda (hipótese em estudo)");
   var few=get("vendas_concentradas");bool enough=few!=null&&!(few.Coverage<.8);if(enough&&few.Text=="sim")v.Suspicions.Add("vendas concentradas em duas carteiras");hint("vendas_ida_volta_pct",x=>enough&&x>=SalesReader.Artificial,x=>N(x)+"% das vendas logo depois da compra da mesma carteira");
   hint("criador_colapsos_n",x=>x>=1,x=>"o criador tem "+N(x)+" token(s) com colapso");hint("financiador_tokens_n",x=>x>=5,x=>"o financiador está ligado a "+N(x)+" tokens");hint("bundle_pct",x=>x>=20,x=>"compras em grupo com "+N(x)+"% do total");hint("insider_pct",x=>x>=20,x=>"possíveis insiders com "+N(x)+"%");hint("sniper_restante_pct",x=>x>=20,x=>"snipers ainda com "+N(x)+"%");
   if(!gone&&!taken&&kept!=null&&burned!=null&&kept.State==ReadingState.Proven&&kept.Value+burned.Value>=95)v.Favor.Add(N(kept.Value+burned.Value)+"% da LP queimada ou bloqueada, lido na cadeia");
   foreach(var need in Needed)if(get(need[0])==null){StudyReading i;all.TryGetValue(need[0],out i);v.Missing.Add(need[1]+": "+(i==null?"não lido":i.Why));}if(sells!=null&&!counted)v.Missing.Add("vendas reais no pool: período lido só em parte");var part=get("lp_livre_pct");bool seen=part!=null&&!(part.Coverage<.95);if(part!=null&&!seen)v.Missing.Add("quem controla a LP: parte dos donos não foi encontrada");
   v.Class=gone?Collapsed:free||taken?Movable:v.Suspicions.Count>0||v.Evidence.Count>0?Suspect:!seen||!counted?Blind:Quiet;return v;
  }
  public static List<StudyReading> Readings(RugView v,StudyReading fall){
   const string source="estudo de risco";Func<string,List<string>,string,StudyReading> list=(k,l,none)=>l.Count==0?new StudyReading{Key=k,State=ReadingState.Unknown,Why=none,Source=source,Rules=Rules}:new StudyReading{Key=k,State=ReadingState.Estimated,Text=string.Join("; ",l),Source=source,Limits="resumo das leituras deste token",Trust=Trust.Medium,Rules=Rules};
   return new List<StudyReading>{v.Class==Blind?new StudyReading{Key="risco_rug",State=ReadingState.Unknown,Why=Blind,Source=source,Rules=Rules}:new StudyReading{Key="risco_rug",State=ReadingState.Estimated,Text=v.Class,Source=source,Trust=v.Class==Collapsed?Trust.High:v.Missing.Count>1?Trust.Low:Trust.Medium,Limits="classe para estudo: não bloqueia, não prevê e não diz que um token é seguro",Rules=Rules},
    list("risco_rug_evidencias",v.Evidence.Concat(v.Favor.Select(f=>"a favor: "+f)).ToList(),"nenhuma evidência lida na cadeia"),list("risco_rug_suspeitas",v.Suspicions,"nenhuma suspeita com os dados lidos"),list("risco_rug_ausencias",v.Missing,"nada faltou")};
  }
 }
}
