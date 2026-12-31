using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Where the observation of the networks meets the window. Each network runs in its own thread, so a slow one delays nobody. The engine reads nothing of this file.
 public partial class MainForm {
  public const int NetStepSeconds=5;
  internal sealed class NetWork {public NetObserver Observer;public string Switch;public Task Running;public bool WasOn;public int Faults;public string Error;public DateTime Rest;public double Next=double.NegativeInfinity;}
  internal List<NetWork> nets;readonly System.Diagnostics.Stopwatch netClock=System.Diagnostics.Stopwatch.StartNew();Grid netGrid,netMarkets;ComboBox netPick;Label netNote;
  internal string NetFolder(string chain){return Path.Combine(folder,"estudos-cadeia","redes",chain);}
  internal static bool NetOn(NetWork w){return Studies.On(w.Switch);}
  partial void NetStart(){NetBuild(new BnbAdapter(),new SolanaAdapter(),new EthereumAdapter());}
  internal void NetBuild(params NetAdapter[] adapters){nets=adapters.Select(a=>new NetWork{Observer=new NetObserver(a,NetFolder(a.Chain.Id)),Switch=a.Access.Study}).ToList();}
  // SpareWeb keeps a reserve for the agent. Beyond it, when a position of the agent is in trouble, the networks wait.
  internal string NetWaits(){return AccessStopped()??AccessYields();}
  partial void NetTick(DateTime now){
   if(nets==null)return;string wait=NetWaits();foreach(var w in nets){
    bool on=NetOn(w);w.Observer.Adapter.Access.Stopped=on?wait:"observação desligada";if(w.Running!=null&&!w.Running.IsCompleted)continue;var x=w;
    if(w.Running!=null){if(w.Running.IsFaulted){w.Error=w.Running.Exception.GetBaseException().GetType().Name;w.Faults++;w.Rest=now.AddMinutes(Math.Min(30,w.Faults*2));Crash("Rede "+w.Observer.Chain.Name,w.Running.Exception.GetBaseException());}else if(on){w.Faults=0;w.Error=null;}w.Running=null;}
    if(!on){if(w.WasOn){w.WasOn=false;w.Running=NetRun(x.Observer.Pause);}continue;}w.WasOn=true;if(now<w.Rest&&w.Rest-now<TimeSpan.FromHours(1)||netClock.Elapsed.TotalSeconds<w.Next)continue;w.Next=netClock.Elapsed.TotalSeconds+NetStepSeconds;w.Running=NetRun(()=>x.Observer.Step());
   }
  }
  // Own threads, below the priority of the window, so a slow node never takes one that the agent needs.
  static Task NetRun(Action a){return Task.Factory.StartNew(()=>{System.Threading.Thread.CurrentThread.Priority=System.Threading.ThreadPriority.BelowNormal;a();},System.Threading.CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);}
  partial void NetClose(){if(nets==null)return;foreach(var w in nets){var x=w;CloseStudy("Rede "+w.Observer.Chain.Name,()=>x.Observer.Stop());}}
  internal List<NetSummary> NetSummaries(){return nets==null?new List<NetSummary>():nets.Select(w=>{var s=w.Observer.Summary(NetOn(w));if(w.Error!=null)s.State="em pausa após erro interno ("+w.Error+")";return s;}).ToList();}
  // The same symbol in two networks, for the eyes only: they are different assets, and nothing adds them.
  internal Dictionary<string,int> NetTwins(){return nets.SelectMany(w=>w.Observer.Markets.Where(m=>m.Closed==null&&!string.IsNullOrWhiteSpace(m.Symbol)).Select(m=>new{Chain=w.Observer.Chain.Id,Symbol=m.Symbol.Trim().ToUpperInvariant()})).Distinct().GroupBy(x=>x.Symbol).Where(g=>g.Count()>1).ToDictionary(g=>g.Key,g=>g.Count());}

  // ---- Laboratory
  partial void NetPage(List<StudyPage> to){to.Add(new StudyPage{Title="Redes",Content=BuildNets(),Render=RenderNets});}
  Control BuildNets(){
   netGrid=G("Rede","Situação","Mercados","Com preço recente","Leituras com preço","Maior intervalo","Criação até descoberta","Resposta p95","Decimais lidas","Custo de ida e volta","Consultas hoje").Widths(85,170,70,100,100,105,110,80,90,130,80).Right(2,3,4,5,6,7,8,9,10);netGrid.Empty="Nenhuma rede.";
   netMarkets=G("Ativo","Endereço","DEX","Preço","Liquidez","Idade do preço","Casas decimais","5 min","30 min","4 h","24 h","Aviso").Widths(85,110,85,85,85,80,75,65,65,65,65,190).Right(3,4,5,6,7,8,9,10);netMarkets.Empty="Nenhum mercado em observação nesta rede. As redes vêm desligadas e são ligadas em Configurações.";
   netPick=Choice(new[]{Chains.Bsc,Chains.Solana,Chains.Ethereum}.Select(c=>(object)Chains.Find(c).Name).ToArray());netPick.SelectedIndex=0;netPick.SelectedIndexChanged+=delegate{RenderNets();};netNote=L("");
   return Stack(new Deck(true,8).AddFixed(Frame(netGrid),150,110).Add(Frame(netMarkets),1,150),Strip(new Picker(netPick,190,"Rede"),netNote));
  }
  static string NetMinutes(double? m){return !m.HasValue?Fmt.None:Fmt.Span(TimeSpan.FromMinutes(m.Value));}
  static string NetSeconds(double? s){return !s.HasValue?Fmt.None:s<120?s.Value.ToString("0",CultureInfo.InvariantCulture)+" s":Fmt.Span(TimeSpan.FromSeconds(s.Value));}
  void RenderNets(){
   if(netGrid==null||nets==null)return;var all=NetSummaries();
   netGrid.Sync(all.Select(s=>{bool on=s.State!="desligada",ok=s.State=="observando";var row=new GridRow(s.Chain,s.Name,char.ToUpper(s.State[0])+s.State.Substring(1),on?s.Open.ToString():Fmt.None,!on||s.Open==0?Fmt.None:s.Fresh+" de "+s.Open,Fmt.Pct(s.Coverage,0),NetSeconds(s.GapMax),NetMinutes(s.DiscoveryP50),s.LatencyP95.HasValue?s.LatencyP95.Value.ToString("0")+" ms":Fmt.None,s.Open==0?Fmt.None:s.Decimals+" de "+s.Open,s.RoundTrip5.HasValue?NetUsd(2*s.SideUsd)+" ("+Fmt.Pct(s.RoundTrip5,s.RoundTrip5<1?2:1)+")":Fmt.None,s.Today.ToString())
     .Tint(1,!on?Theme.Text3:ok?Theme.Cyan:Theme.Amber).Tip(1,s.LastFault==null?"Nenhuma falha registrada nesta sessão.":"Última falha: "+s.LastFault).Tip(4,"Mercados atuais. Leituras de preço que serviram, de todas as que venceram. O que falta tem motivo no relatório.").Tip(6,"Mediana. Só mercados cuja fonte informou a hora de criação. Vêm da lista de projetos divulgados, não de todos os tokens novos.").Tip(5,"Maior tempo entre dois preços do mesmo mercado nesta sessão.").Tip(9,"Só o que a rede cobra para comprar e vender US$ 5. "+(s.CostText??"")+". "+(s.CostLimits??s.CostWhy??"Custo não lido nesta rede."));return row;}).ToList());
   string name=Convert.ToString(netPick.SelectedItem);var w=nets.FirstOrDefault(x=>x.Observer.Chain.Name==name);if(w==null){netMarkets.Sync(new List<GridRow>());return;}var twins=NetTwins();var now=DateTime.UtcNow;var markets=w.Observer.Markets;
   netMarkets.Sync(markets.Where(m=>m.Closed==null).OrderByDescending(m=>m.Discovered).Take(NetObserver.Most).Select(m=>{
    int nets2;var notes=new List<string>();if(m.LastGood==DateTime.MinValue||(now-m.LastGood).TotalSeconds>2*NetObserver.OldSeconds)notes.Add("Sem preço: "+(m.LastMiss??"aguardando"));if(m.Same>0)notes.Add("Nome repetido na rede");if(m.Symbol!=null&&twins.TryGetValue(m.Symbol.Trim().ToUpperInvariant(),out nets2))notes.Add("Nome repetido em "+nets2+" redes");if(m.From!=null)notes.Add("Mudou de mercado");if(m.Flagged>0)notes.Add(m.Flagged+(m.Flagged==1?" cotação com ressalva":" cotações com ressalva"));
    if(m.CanFreeze)notes.Add("Contas podem ser congeladas");
    Func<int,string> back=h=>{var o=m.Outcomes.FirstOrDefault(x=>x.Minutes==h);return o==null?"…":o.Return.HasValue?Fmt.Change(o.Return):Fmt.None;};string note=string.Join(". ",notes);
    var row=new GridRow(m.Address+"|"+m.Pair,string.IsNullOrWhiteSpace(m.Symbol)?Fmt.None:m.Symbol,Fmt.Short(m.Address),m.Dex,Fmt.Price(m.Price),Fmt.Usd(m.Liquidity),m.LastGood==DateTime.MinValue?Fmt.None:NetSeconds((now-m.LastGood).TotalSeconds),m.Decimals.HasValue?m.Decimals.ToString():Fmt.None,back(5),back(30),back(240),back(1440),note).Tip(1,m.Address).Tip(11,note+(note.Contains("repetido")?". O nome não identifica o ativo: confira o endereço.":""));
    int c=7;foreach(int h in new[]{5,30,240,1440}){var o=m.Outcomes.FirstOrDefault(x=>x.Minutes==h);if(o!=null)row.Tip(c,o.Miss??"Preço bruto, sem custos.");if(o!=null&&o.Return.HasValue)row.Tint(c,Sign(o.Return));c++;}return row;}).ToList());
   netNote.Text="Só observação. Nada nesta tela compra, vende ou usa os filtros do agente. Cada rede tem cota, arquivos e amostra próprios.";
  }

  // ---- Report and files
  partial void NetReport(List<StudyReport> to){if(nets!=null&&nets.Any(NetOn))to.Add(new StudyReport{Front="P1-E",Title="Observação das redes",Text=NetText(NetSummaries())});}
  internal static string NetText(List<NetSummary> all){
   var b=new StringBuilder("Observação das redes. Nada aqui compra, vende ou muda uma regra. Os números de uma rede não valem para outra.\r\n");
   foreach(var s in all){
    b.Append("\r\n"+s.Name+": "+s.State+". Amostra "+s.Cohort+".\r\n");if(s.State=="desligada")continue;
    b.Append("  Mercados em observação: "+s.Open+". Já encerrados: "+s.Closed+". Sem vaga: "+s.NoPlace+". Divulgados sem mercado com preço: "+s.NoMarket+". Mudaram de mercado: "+s.Moved+".\r\n");
    b.Append("  Com preço recente: "+s.Fresh+" de "+s.Open+". Leituras com preço: "+s.Good+" de "+s.Slots+(s.Coverage.HasValue?" ("+Fmt.Pct(s.Coverage,1)+")":"")+". Com ressalva: "+s.Flagged+".\r\n");
    if(s.Misses.Count>0)b.Append("  Motivos das leituras sem preço, desde o início da amostra: "+string.Join("; ",s.Misses.OrderByDescending(x=>x.Value).Select(x=>x.Key+" "+x.Value))+".\r\n");
    b.Append("  Tempo entre dois preços: mediana "+NetSeconds(s.GapP50)+", p95 "+NetSeconds(s.GapP95)+", maior "+NetSeconds(s.GapMax)+".\r\n");
    b.Append("  Da criação do mercado à descoberta: mediana "+NetMinutes(s.DiscoveryP50)+", p95 "+NetMinutes(s.DiscoveryP95)+". Até o primeiro preço: mediana "+NetMinutes(s.FirstQuoteP50)+".\r\n");
    b.Append("  Desfechos medidos e sem dado: "+string.Join("; ",s.Horizons.Select(h=>(h.Key<60?h.Key+" min":h.Key/60+" h")+" "+h.Value[0]+" e "+h.Value[1]))+".\r\n");
    if(s.Homonyms>0)b.Append("  Mercados cujo símbolo se repete nesta rede: "+s.Homonyms+". São ativos diferentes e nunca se somam.\r\n");
    b.Append("  Casas decimais lidas na cadeia: "+s.Decimals+" de "+s.Open+". Idade do último bloco: "+NetSeconds(s.BlockAge)+".\r\n");
    b.Append("  Tempo de resposta das fontes: p50 "+NetMs(s.LatencyP50)+", p95 "+NetMs(s.LatencyP95)+", p99 "+NetMs(s.LatencyP99)+". Consultas hoje: "+s.Today+" de "+NetAccess.PerDay+". Arquivos: "+(s.Bytes/1048576.0).ToString("0.#")+" de "+NetObserver.Quota/1048576+" MB.\r\n");
    b.Append("  Custo só da rede em uma ida e volta: "+(s.SideUsd.HasValue?NetUsd(2*s.SideUsd)+", ou "+Fmt.Pct(s.RoundTrip5,s.RoundTrip5<1?2:1)+" de US$ 5"+(s.DepositUsd.HasValue?". Depósito que volta ao fechar a conta: "+Fmt.Money(s.DepositUsd):""):"desconhecido"+(s.CostWhy==null?"":", "+s.CostWhy))+". "+(s.CostLimits??"")+"\r\n");
    if(s.Chain==Chains.Bsc)b.Append("  Aqui a BNB Chain é uma coleta à parte, com os mesmos critérios das outras, e não o que o agente observa. Casas decimais, trocas e custo exigem o acesso experimental à cadeia.\r\n");
    if(s.LastFault!=null)b.Append("  Última falha: "+s.LastFault+".\r\n");
   }
   b.Append("\r\nLimites: os ativos vêm da lista de projetos divulgados na DEX Screener, que não representa todos os tokens novos. Os preços são de uma só fonte. Os retornos são brutos, sem custos, e não indicam lucro possível.\r\n");return b.ToString();
  }
  // A cost under one cent is not zero.
  static string NetUsd(double? v){return v>0&&v<.1?"$"+v.Value.ToString("0.0000",CultureInfo.InvariantCulture):Fmt.Money(v);}
  static string NetMs(double? n){return n.HasValue?n.Value.ToString("0",CultureInfo.InvariantCulture)+" ms":Fmt.None;}
  // Everything but the quotes, which have only their two newest days. No file says anything about the person: only public markets.
  partial void NetExport(string stage){
   if(nets==null)return;string root=Path.Combine(stage,"redes");foreach(var w in nets){
    var from=new DirectoryInfo(NetFolder(w.Observer.Chain.Id));if(!from.Exists)continue;string to=Path.Combine(root,w.Observer.Chain.Id);Directory.CreateDirectory(to);
    var days=from.GetFiles("cotacoes-*.csv").OrderByDescending(f=>f.Name,StringComparer.Ordinal).Take(2);foreach(var f in from.GetFiles("*.csv").Where(f=>!f.Name.StartsWith("cotacoes-",StringComparison.Ordinal)).Concat(days))using(var r=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var o=File.Create(Path.Combine(to,f.Name)))r.CopyTo(o);
   }
   if(Directory.Exists(root))File.WriteAllText(Path.Combine(root,"resumo.txt"),NetText(NetSummaries()),new UTF8Encoding(true));
  }
 }
}
