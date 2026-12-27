using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // Visual filter of a list. It never reaches the engine: the agent keeps evaluating every token with its own limits.
 public sealed class VisualFilter {
  public Dictionary<string,double> Min=new Dictionary<string,double>(),Max=new Dictionary<string,double>();
  public Dictionary<string,bool> Flags=new Dictionary<string,bool>();public List<string> States=new List<string>();public string Strategy="",Structure="";
  public int Active{get{return Min.Keys.Union(Max.Keys).Count()+Flags.Count+(States.Count>0?1:0)+(Strategy.Length>0?1:0)+(Structure.Length>0?1:0);}}
  public VisualFilter Copy(){return new VisualFilter{Min=new Dictionary<string,double>(Min),Max=new Dictionary<string,double>(Max),Flags=new Dictionary<string,bool>(Flags),States=new List<string>(States),Strategy=Strategy,Structure=Structure};}
  public VisualFilter Clean(){
   Min=Keep(Min);Max=Keep(Max);
   Flags=(Flags??new Dictionary<string,bool>()).Where(x=>FilterFields.Checks.Any(c=>c.Key==x.Key)).ToDictionary(x=>x.Key,x=>x.Value);
   States=(States??new List<string>()).Where(x=>FilterFields.States.Contains(x)).Distinct().ToList();Strategy=Strategy??"";Structure=Structure??"";return this;
  }
  static Dictionary<string,double> Keep(Dictionary<string,double> map){return (map??new Dictionary<string,double>()).Where(x=>FilterFields.Numbers.Any(n=>n.Key==x.Key)&&Fmt.Known(x.Value)).ToDictionary(x=>x.Key,x=>x.Value);}
  // A value that is missing never passes an active filter: absence of data is not a sign of safety.
  public bool Pass(TokenView v){
   foreach(var x in Min){double? n=FilterFields.Number(x.Key).Read(v);if(!Fmt.Known(n)||n<x.Value)return false;}
   foreach(var x in Max){double? n=FilterFields.Number(x.Key).Read(v);if(!Fmt.Known(n)||n>x.Value)return false;}
   foreach(var x in Flags){bool? b=FilterFields.Checks.First(c=>c.Key==x.Key).Read(v);if(!b.HasValue||b.Value!=x.Value)return false;}
   if(States.Count>0&&!States.Any(s=>FilterFields.InState(s,v)))return false;
   if(Strategy.Length>0&&v.Strategy!=Strategy)return false;
   return Structure.Length==0||v.T.FreshChart&&v.T.Structure==Structure;
  }
 }
 public sealed class FilterPreset {
  public string Name;public VisualFilter Filter=new VisualFilter();
  public static List<FilterPreset> Defaults(){
   var liquid=new FilterPreset{Name="Com liquidez"};liquid.Filter.Min["liquidez"]=10000;liquid.Filter.Min["volume"]=500;
   var audited=new FilterPreset{Name="Auditados"};audited.Filter.Flags["honeypot"]=false;audited.Filter.Flags["mint"]=false;audited.Filter.Flags["blacklist"]=false;audited.Filter.Max["imposto"]=5;
   return new List<FilterPreset>{new FilterPreset{Name="Todos"},liquid,audited};
  }
 }
 public sealed class NumberFilter {public string Key,Label,Group,Unit;public Func<TokenView,double?> Read;}
 public sealed class CheckFilter {public string Key,Label,Yes="Sim",No="Não";public Func<TokenView,bool?> Read;}
 public static class FilterFields {
  static NumberFilter N(string group,string key,string label,string unit,Func<TokenView,double?> read){return new NumberFilter{Group=group,Key=key,Label=label,Unit=unit,Read=read};}
  static bool? F(int? x){return x==1?true:x==0?(bool?)false:null;}
  public static readonly NumberFilter[] Numbers={
   N("Mercado","mc","Market cap","US$",v=>v.T.MC),N("Mercado","liquidez","Liquidez","US$",v=>v.T.Liquidity),N("Mercado","volume","Volume 5 min","US$",v=>v.T.Volume),N("Mercado","idade","Idade do pool","min",v=>v.T.Age),
   N("Mercado","txs","Transações 5 min","",v=>v.T.Buys+v.T.Sells),N("Mercado","variacao","Variação 5 min","%",v=>v.T.Change),N("Mercado","compras","Compras 5 min","",v=>v.T.Buys),N("Mercado","vendas","Vendas 5 min","",v=>v.T.Sells),
   N("Segurança","top","Top holders","%",v=>v.T.EffectiveTop),N("Segurança","dev","Desenvolvedor","%",v=>v.T.Dev),N("Segurança","imposto","Maior imposto","%",v=>v.T.EffectiveBuyTax.HasValue&&v.T.EffectiveSellTax.HasValue?(double?)Math.Max(v.T.EffectiveBuyTax.Value,v.T.EffectiveSellTax.Value):null),N("Segurança","lp","LP bloqueada reportada","%",v=>v.T.LP),N("Segurança","bloco","Concentração por bloco","%",v=>v.T.RecentChain?v.T.PeakBlockShare:null),
   N("Inteligência","oportunidade","Oportunidade","",v=>v.T.Opportunity),N("Inteligência","risco","Risco","",v=>v.T.Risk),N("Inteligência","narrativa","Narrativa","",v=>v.T.NarrativeScore),N("Inteligência","cobertura","Cobertura dos dados","%",v=>DataTrace.Coverage(v.T)),N("Inteligência","transferencias","Transferências na amostra","",v=>v.T.RecentChain?v.T.TransferEvents:null)};
  public static NumberFilter Number(string key){return Numbers.First(n=>n.Key==key);}
  public static readonly CheckFilter[] Checks={
   new CheckFilter{Key="honeypot",Label="Honeypot",Yes="Sinalizado",No="Não sinalizado",Read=v=>F(v.T.EffectiveHoney)},new CheckFilter{Key="mint",Label="Mint",Yes="Sinalizado",No="Não sinalizado",Read=v=>F(v.T.Mint)},
   new CheckFilter{Key="blacklist",Label="Blacklist",Yes="Sinalizada",No="Não sinalizada",Read=v=>F(v.T.Blacklist)},new CheckFilter{Key="dono",Label="Poderes do dono",Yes="Críticos",No="Sem críticos",Read=v=>!v.T.RecentSecurity||v.T.OwnerRisks==null?(bool?)null:v.T.OwnerRisks.Length>0?true:string.IsNullOrEmpty(v.T.OwnerMissing)?(bool?)false:null}};
  public static readonly string[] States={"Novos pares","Migrados","Em observação","Elegíveis","Rejeitados","Comprados","Favoritos"};
  public static bool InState(string state,TokenView v){return TokenViews.Match(state,v);}
  public static readonly string[] Structures={"Alta HH/HL","Rompimento alta","Lateral / indefinida","Baixa LH/LL","Rompimento baixa"};
 }
}
