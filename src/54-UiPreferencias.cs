using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // Everything in this file is visual. It is stored apart from the agent's settings and the engine never reads it.
 public sealed class ColumnPrefs {
  public string View,Sort="recente",Preset="Todos";public bool Ascending,Hidden;public VisualFilter Filter=new VisualFilter();
  public ColumnPrefs(){}
  public ColumnPrefs(string view,string sort){View=view;Sort=sort;}
 }
 public sealed class UiPrefs {
  public int Version=1;
  public string Density="Normal",Wallet,Network=Chains.Bsc;public bool NativeCoin;public bool Animations=true,HoverFreeze=true,Images=true,TableMode,ShowIgnored,InspectorOpen=true,FollowWallet=true,ExitStudy,LightFollow;public Dictionary<string,bool> Studies=new Dictionary<string,bool>();public int InspectorWidth=360,LogsGb=1; // LogsGb = room for the detailed logs. LightFollow = the study of the refusals without a place may ask the source, off until the person turns it on
  public List<ColumnPrefs> Columns=DefaultColumns();public double[] ColumnWeights;
  public ColumnPrefs Radar=new ColumnPrefs("Todos","oportunidade");
  public List<string> Metrics=new List<string>(TokenMetrics.Defaults);public List<string> TableColumns=new List<string>(TokenTable.Defaults);
  public List<string> Favorites=new List<string>(),Follow=new List<string>(),Ignored=new List<string>();
  public List<FilterPreset> Presets=FilterPreset.Defaults();

  public static List<ColumnPrefs> DefaultColumns(){return new List<ColumnPrefs>{new ColumnPrefs(TokenViews.New,"recente"),new ColumnPrefs(TokenViews.Watching,"estado"),new ColumnPrefs(TokenViews.Migrated,"volume")};}
  // Repairs values from another version or edited by hand; unknown ones go back to the default.
  public UiPrefs Clean(){
   if(Density!="Compacto"&&Density!="Expandido")Density="Normal";Studies=Studies??new Dictionary<string,bool>();LogsGb=Math.Max(1,Math.Min(20,LogsGb));InspectorWidth=Math.Max(320,Math.Min(560,InspectorWidth));
   if(Columns==null||Columns.Count!=3||Columns.Any(c=>c==null||!TokenViews.All.Contains(c.View)))Columns=DefaultColumns();if(Columns.All(c=>c.Hidden))Columns[0].Hidden=false;
   if(Radar==null||!TokenViews.All.Contains(Radar.View))Radar=new ColumnPrefs("Todos","oportunidade");
   foreach(var c in Columns.Concat(new[]{Radar})){if(!TokenOrder.Known(c.Sort))c.Sort="oportunidade";c.Filter=(c.Filter??new VisualFilter()).Clean();c.Preset=c.Preset??"";}
   Metrics=(Metrics??new List<string>()).Where(TokenMetrics.Known).Distinct().ToList();
   TableColumns=(TableColumns??new List<string>()).Where(TokenTable.Known).Distinct().ToList();if(TableColumns.Count==0)TableColumns=new List<string>(TokenTable.Defaults);
   Favorites=Addresses(Favorites);Follow=Addresses(Follow);Ignored=Addresses(Ignored);
   Presets=(Presets??new List<FilterPreset>()).Where(p=>p!=null&&!string.IsNullOrWhiteSpace(p.Name)&&p.Filter!=null).GroupBy(p=>p.Name).Select(g=>g.First()).Take(40).ToList();
   foreach(var p in Presets)p.Filter.Clean();if(!Presets.Any(p=>p.Name=="Todos"))Presets.Insert(0,FilterPreset.Defaults()[0]);
   return this;
  }
  static List<string> Addresses(List<string> list){return (list??new List<string>()).Select(PrefAddress).Where(x=>x!=null).Distinct(StringComparer.Ordinal).Take(500).ToList();}
  static string PrefAddress(string key){
   if(string.IsNullOrEmpty(key))return null;
   if(PublicApi.IsAddress(key))return key.ToLowerInvariant();
   var p=key.Split('|');if(p.Length!=4||!StudiesP2.Networks.Contains(p[0]))return null;
   try{return new AssetKey(p[1],p[2],p[3],p[0]).ToString();}catch(ArgumentException){return null;}
  }
  public static bool Flip(List<string> list,string address){string a=address.ToLowerInvariant();if(list.Remove(a))return false;list.Add(a);return true;}
 }

 // Which tokens a list shows. Every rule uses only what the engine already knows about the token.
 public static class TokenViews {
  public const string New="Novos pares",Watching="Em observação",Stretch="Reta final",Migrated="Migrados";
  public static readonly string[] All={New,Watching,Stretch,Migrated,"Todos","Favoritos","Elegíveis","Comprados","Rejeitados"};
  public const double NewMinutes=1440,StretchPercent=50;
  public static bool Match(string view,TokenView v){
   var t=v.T;switch(view){
    case New:return t.Migrated!=true&&t.Age.HasValue&&t.Age<=NewMinutes;
    case Watching:return v.Tracked;
    case Stretch:return t.Migrated==false&&t.CurveProgress>=StretchPercent;
    case Migrated:return t.Migrated==true;
    case "Favoritos":return v.Favorite;
    case "Elegíveis":return v.State==AgentState.Eligible||v.State==AgentState.Queued||v.State==AgentState.Watching;
    case "Comprados":return v.State==AgentState.Bought;
    case "Rejeitados":return v.State==AgentState.Rejected;
    default:return true;
   }
  }
  public static string About(string view){
   switch(view){
    case New:return "Pools criados há até 24 horas segundo o DEX Screener, sem migração confirmada.";
    case Watching:return "Candidatos que o agente acompanha: comprados, em fila, em observação, aprovados no filtro de mercado de um perfil ou marcados por você.";
    case Stretch:return "Tokens na curva do Four.meme com pelo menos 50% da arrecadação, lida do contrato. Sem essa leitura, o token não aparece aqui.";
    case Migrated:return "Migração do Four.meme confirmada no contrato (liquidityAdded = true).";
    default:return "Lista de tokens do radar.";
   }
  }
  public static string Empty(string view){
   switch(view){
    case New:return "Nenhum pool de até 24 horas no radar agora.";
    case Watching:return "Nenhum candidato em acompanhamento. O agente adiciona tokens que passam no filtro de mercado de um perfil.";
    case Stretch:return "Nenhuma curva com progresso lido no contrato. O agente só consulta esse dado quando investiga o token.";
    case Migrated:return "Nenhuma migração confirmada no contrato ainda. A confirmação chega com a investigação de cada token.";
    case "Favoritos":return "Marque a estrela de um token para vê-lo aqui enquanto estiver no radar.";
    default:return "Nenhum token nesta lista agora.";
   }
  }
 }
 public static class TokenOrder {
  public static readonly string[][] All={new[]{"oportunidade","Oportunidade"},new[]{"recente","Mais recentes"},new[]{"mc","Market cap"},new[]{"liquidez","Liquidez"},new[]{"volume","Volume 5 min"},new[]{"variacao","Variação 5 min"},new[]{"risco","Menor risco"},new[]{"holders","Holders"},new[]{"txs","Transações 5 min"},new[]{"estado","Decisão do agente"},new[]{"progresso","Progresso da curva"}};
  public static bool Known(string key){return All.Any(x=>x[0]==key);}
  public static string Label(string key){return All.Where(x=>x[0]==key).Select(x=>x[1]).FirstOrDefault()??key;}
  // Tokens without the value always go to the end, in both directions.
  public static IEnumerable<TokenView> Sort(IEnumerable<TokenView> rows,string key,bool ascending){
   Func<TokenView,double?> by=Value(key);bool up=ascending!=(key=="recente"||key=="risco"||key=="estado");
   var known=rows.OrderBy(v=>Fmt.Known(by(v))?0:1);
   return (up?known.ThenBy(v=>by(v)??0):known.ThenByDescending(v=>by(v)??0)).ThenBy(v=>v.Address,StringComparer.Ordinal);
  }
  static Func<TokenView,double?> Value(string key){
   switch(key){
    case "recente":return v=>v.T.Age;case "mc":return v=>v.T.MC;case "liquidez":return v=>v.T.Liquidity;case "volume":return v=>v.T.Volume;case "variacao":return v=>v.T.Change;
    case "risco":return v=>v.T.Risk;case "holders":return v=>v.T.Holders;case "txs":return v=>v.T.Buys+v.T.Sells;case "estado":return v=>(double)v.State;case "progresso":return v=>v.T.CurveProgress;default:return v=>v.T.Opportunity;
   }
  }
 }
}
