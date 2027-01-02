using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace BNBIntelligence {
 // Shared contracts of round P1. docs/memoria/CONTRACTS.md explains who owns each part. The engine reads nothing from here.

 // ---- One observation of one market, from any network. It is a record of a study: it never becomes a quote, an order or a price of the engine.
 public sealed class MarketPoint {
  public AssetKey Asset;public string Source,Symbol,Amm,QuoteAsset,Why; // Amm = v2, v3, v4, clmm, dlmm, cpmm, curva... Null = not known. Why = what is missing
  public double? PriceUsd,LiquidityUsd,Volume5mUsd,BaseReserve,QuoteReserve; // the reserves already divided by the decimals
  public int? BaseDecimals,QuoteDecimals;public DateTime? CreatedAt;
  public DateTime? SourceAt;public long? Block; // the time of the fact, by the source. Null = the source does not say it, and the age is unknown
  public DateTime KnownAt; // when the program received it, UTC
  public static string Flaw(MarketPoint p){
   if(p==null||p.Asset==null)return "sem mercado";if(string.IsNullOrEmpty(p.Source))return "sem fonte";if(p.KnownAt==DateTime.MinValue||p.KnownAt.Kind!=DateTimeKind.Utc||p.SourceAt.HasValue&&p.SourceAt.Value.Kind!=DateTimeKind.Utc||p.CreatedAt.HasValue&&p.CreatedAt.Value.Kind!=DateTimeKind.Utc)return "hora sem fuso UTC";
   foreach(var v in new[]{p.PriceUsd,p.LiquidityUsd,p.Volume5mUsd,p.BaseReserve,p.QuoteReserve})if(v.HasValue&&(double.IsNaN(v.Value)||double.IsInfinity(v.Value)||v.Value<0))return "numero invalido";
   if(p.PriceUsd==0)return "preco zero nao e preco";if(p.BaseDecimals.HasValue&&(p.BaseDecimals<0||p.BaseDecimals>36)||p.QuoteDecimals.HasValue&&(p.QuoteDecimals<0||p.QuoteDecimals>36))return "casas decimais invalidas";
   return !p.PriceUsd.HasValue&&string.IsNullOrEmpty(p.Why)?"sem preco e sem motivo":null;
  }
 }
 // The cost of one simple transaction and of one swap in a network. Unknown stays null: a network without a reading has no cost, and not a free one.
 public sealed class NetworkCost {public string Chain,Source,Why;public double? SwapUsd,NativeUsd;public DateTime KnownAt;}
 // Front E publishes the points of the observed networks, front A the ones of its other sources. Anyone may listen. A listener that fails three times is out.
 public static class MarketFeed {
  static readonly Fan<MarketPoint> fan=new Fan<MarketPoint>("Mercado");static readonly object gate=new object();static readonly Dictionary<string,NetworkCost> costs=new Dictionary<string,NetworkCost>(StringComparer.Ordinal);
  public static void Listen(string study,Action<MarketPoint> hear){fan.Listen(study,hear);}public static void Silence(string study){fan.Silence(study);}
  // Throws when the point is malformed: the defect must appear in the tests of who made it.
  public static void Publish(MarketPoint p){string flaw=MarketPoint.Flaw(p);if(flaw!=null)throw new ArgumentException("Mercado: "+flaw);fan.Raise(p);}
  public static void Cost(NetworkCost c){if(c==null||Chains.Find(c.Chain)==null||c.KnownAt.Kind!=DateTimeKind.Utc||!c.SwapUsd.HasValue&&string.IsNullOrEmpty(c.Why)||c.SwapUsd<0||c.NativeUsd<=0)throw new ArgumentException("custo de rede invalido");lock(gate)costs[c.Chain]=c;}
  public static NetworkCost CostOf(string chain){lock(gate){NetworkCost c;return costs.TryGetValue(chain,out c)?c:null;}} // null = never read
  public static FanListener[] Listeners{get{return fan.All;}}
  internal static void Reset(){fan.Reset();lock(gate)costs.Clear();}
 }

 // ---- One event for many studies, and no study can hurt another or who raised it.
 public class FanListener {public string Study;public int Faults,Total;public double Ms,Longest;public bool Out;}
 public sealed class Fan<T> {
  sealed class One:FanListener {public Action<T> Hear;}
  readonly string name;readonly object gate=new object();One[] list=new One[0];public Fan(string name){this.name=name;}
  public FanListener[] All{get{return list;}}
  public void Listen(string study,Action<T> hear){lock(gate)list=list.Where(x=>x.Study!=study).Concat(new[]{new One{Study=study,Hear=hear}}).ToArray();}
  public void Silence(string study){lock(gate)list=list.Where(x=>x.Study!=study).ToArray();}
  public void Reset(){lock(gate)list=new One[0];}
  public void Raise(T value){foreach(var x in list){if(x.Out)continue;var w=Stopwatch.StartNew();try{x.Hear(value);x.Total++;}catch(Exception e){if(++x.Faults>=Moments.MaxFaults)x.Out=true;try{DiagnosticsLog.Write("falhas","origem,tipo,detalhe",name+": "+x.Study,e.GetType().Name,x.Out?"parou de escutar":"falha "+x.Faults);}catch{}}double ms=w.Elapsed.TotalMilliseconds;x.Ms+=ms;x.Longest=Math.Max(x.Longest,ms);}}
 }

 // ---- What the program writes in its own records, told to a study in the same instant: requests ("api_health"), quotes, decisions, costs, exits and all the others.
 // So a study can measure the engine without one line in the code that decides. The values are the ones of the columns, in the order of the header, without the time and the session.
 // It runs in the thread of who wrote, and often inside the lock of the records: keep a copy of what matters and leave, in less than 1 ms, without asking the network and without waiting for another lock.
 public static class LogTaps {
  static readonly object gate=new object();static Dictionary<string,Fan<object[]>> fans=new Dictionary<string,Fan<object[]>>(StringComparer.Ordinal);[ThreadStatic] static bool inside;
  public static void Listen(string study,string file,Action<object[]> hear){lock(gate){Fan<object[]> f;if(!fans.TryGetValue(file,out f)){var copy=new Dictionary<string,Fan<object[]>>(fans,StringComparer.Ordinal);copy[file]=f=new Fan<object[]>("Registro "+file);fans=copy;}f.Listen(study,hear);}}
  public static void Silence(string study){foreach(var f in fans.Values)f.Silence(study);}
  public static FanListener[] Listeners{get{return fans.Values.SelectMany(f=>f.All).ToArray();}}
  internal static void Reset(){lock(gate)fans=new Dictionary<string,Fan<object[]>>(StringComparer.Ordinal);}
  // What a listener writes does not come back to the listeners, or two of them could call each other for ever.
  internal static void Raise(string file,object[] values){Fan<object[]> f;if(inside||fans.Count==0||values==null||!fans.TryGetValue(file,out f))return;inside=true;try{f.Raise(values);}finally{inside=false;}}
 }

 // ---- The switches of round P1. All of them begin off, the ones that ask nothing too.
 public static class StudiesP1 {
  public const string Prices="confiabilidade_cotacoes",OtherSources="fontes",Discovery="descoberta",Candidate="candidato",Cases="casos",Fills="execucao_simulada",FillsChain="execucao_cadeia",Bsc="rede_bsc",Solana="rede_solana",Ethereum="rede_ethereum",Forensic="forense",Families="familias",Models="modelos";
  internal static readonly StudySwitch[] All={
   new StudySwitch{Key=Prices,Front="P1-A",Title="Qualidade das cotações das posições",Note="Mede atraso, idade e períodos sem preço confiável. Não faz consultas."},
   new StudySwitch{Key=OtherSources,Front="P1-A",Title="Outras fontes de preço para posições",Note="Compara o preço das posições abertas com fontes independentes. Só registra.",Asks=true},
   new StudySwitch{Key=Discovery,Front="P1-B",Title="Medição do scanner",Note="Mede o tempo entre criação, descoberta e avaliação. Não faz consultas."},
   new StudySwitch{Key=Candidate,Front="P1-B",Title="Scanner experimental",Note="Procura e reavalia tokens em paralelo, sem entregar nada ao agente.",Asks=true},
   new StudySwitch{Key=Cases,Front="P1-C",Title="Diagnóstico de cada operação",Note="Guarda o que era conhecido na entrada e durante a posição. Não faz consultas."},
   new StudySwitch{Key=Fills,Front="P1-D",Title="Execução simulada com custos completos",Note="Refaz cada operação em um simulador à parte. Não muda o saldo e não faz consultas."},
   new StudySwitch{Key=FillsChain,Front="P1-D",Title="Reservas do pool para a execução simulada",Note="Lê as reservas na BNB Chain. Exige também o acesso experimental.",Asks=true},
   new StudySwitch{Key=Bsc,Front="P1-E",Title="Observação da BNB Chain",Note="A mesma coleta das outras redes, para comparar a cobertura.",Asks=true},
   new StudySwitch{Key=Solana,Front="P1-E",Title="Observação da Solana",Note="Este estudo só coleta dados. O Auto Paper da rede controla as compras simuladas.",Asks=true},
   new StudySwitch{Key=Ethereum,Front="P1-E",Title="Observação da Ethereum",Note="Este estudo só coleta dados. O Auto Paper da rede controla as compras simuladas.",Asks=true},
   new StudySwitch{Key=Forensic,Front="P1-F",Title="Sinais forenses experimentais",Note="Junta o que os outros estudos já leram. Não faz consultas."},
   new StudySwitch{Key=Families,Front="P1-F",Title="Famílias de contratos",Note="Lê o código dos contratos na BNB Chain. Exige também o acesso experimental.",Asks=true},
   new StudySwitch{Key=Models,Front="P1-G",Title="Modelos em observação",Note="Calcula previsões e registra o acerto. Nenhum modelo muda uma decisão."}};
 }
}
