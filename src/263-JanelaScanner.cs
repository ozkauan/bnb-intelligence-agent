using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Round P2, front B, in the window. Each network has its own two threads, that do not depend on the screen: a frozen window does not stop the price of a position.
 // A thread only exists while it has something to do.
 public sealed class NetTurns {
  public const int StepMs=5000,ExitMs=2000;public readonly NetScanner Scanner;readonly Func<bool> on;readonly Action<string,Exception> crash;readonly System.Threading.ManualResetEvent stop=new System.Threading.ManualResetEvent(false);readonly object gate=new object();bool scan,exits;
  public int Faults;public NetTurns(NetScanner scanner,Func<bool> on,Action<string,Exception> crash){Scanner=scanner;this.on=on;this.crash=crash;scanner.Woken=()=>Wake(false);}
  bool Busy(bool exit){return exit?Scanner.Holding:on()||Studies.On(StudiesP2.After)&&Scanner.Following;}
  public void Wake(bool scanToo){if(scanToo)Begin(false);Begin(true);}
  void Begin(bool exit){
   if(stop.WaitOne(0)||!Busy(exit))return;lock(gate){if(exit?exits:scan)return;if(exit)exits=true;else scan=true;}
   new System.Threading.Thread(()=>Run(exit)){IsBackground=true,Name=(exit?"Saídas ":"Scanner ")+Scanner.Net.Name,Priority=exit?System.Threading.ThreadPriority.Normal:System.Threading.ThreadPriority.BelowNormal}.Start();
  }
  void Run(bool exit){
   int row=0;while(true){
    int wait=exit?ExitMs:StepMs;try{if(exit)Scanner.Exits();else Scanner.Step(on());row=0;}
    catch(Exception e){System.Threading.Interlocked.Increment(ref Faults);row++;if(!exit)wait=Math.Min(300000,wait*(1<<Math.Min(6,row)));try{if(row<=3)crash((exit?"Saídas ":"Scanner ")+Scanner.Net.Name,e);}catch(Exception){}}
    bool end=stop.WaitOne(wait);lock(gate)if(end||!Busy(exit)){if(exit)exits=false;else scan=false;break;}
   }
   // The last turn gives back the places of the quota.
   if(exit)try{Scanner.Exits();}catch(Exception){}
  }
  public void Stop(){stop.Set();Scanner.Stop();}
 }
 public partial class MainForm {
  internal List<NetTurns> tri;Grid triGrid,triMarkets,triNodes,triDex;ComboBox triPick;Label triNote,triOwnNote;internal TextField triOwn;bool triOwnBad;
  internal string TriFolder(string chain){return Path.Combine(folder,"estudos-cadeia","redes-scanner",chain);}
  partial void TriStart(){
   Func<double> mono=NetAccess.Mono;triOwnBad=!OwnNode.Load(folder);var radar=new NetRadar(StudiesP2.Networks,mono);
   tri=StudiesP2.Networks.Select(c=>{var s=new NetScanner(c,radar,TriFolder(c),null,mono);string key=StudiesP2.Operate(c);return new NetTurns(s,()=>Studies.On(key),TriCrash);}).ToList();foreach(var t in tri)NetDesks.Register(t.Scanner);
  }
  // Called by the threads of the networks.
  void TriCrash(string what,Exception e){DiagnosticsLog.Write("falhas","origem,tipo,detalhe",what,e.GetType().Name,e.Message);}
  // The scan yields when the agent of BNB Chain has a position in trouble. The exits of the networks never do.
  partial void TriTick(DateTime now){
   if(tri==null)return;string stop=AccessStopped(),wait=stop??AccessYields();foreach(var t in tri){t.Scanner.Scan.Stopped=wait??(Studies.On(StudiesP2.Operate(t.Scanner.Chain))?null:"a rede está desligada");t.Scanner.After.Stopped=wait;t.Scanner.Exit.Stopped=closing?stop:null;t.Wake(true);}
  }
  partial void TriClose(){if(tri==null)return;foreach(var t in tri){var x=t;CloseStudy("Scanner "+t.Scanner.Net.Name,()=>x.Stop());}}

  // ---- Screen Redes
  partial void TriPage(List<StudyPage> to){to.Add(new StudyPage{Title="Scanner",Content=BuildTri(),Render=RenderTri});
   triDex=G("Rede","DEX","Suporte","Descoberta","Preço","Segunda fonte","O que isso quer dizer").Widths(80,190,90,260,110,190,420);to.Add(new StudyPage{Title="DEX",Content=Stack(Frame(triDex),Strip(L("Sem a segunda fonte de preço, um mercado é acompanhado e não é comprado."))),Render=()=>triDex.Sync(DexCoverage.All.Select(d=>new GridRow(d.Chain+d.Dex,Chains.Find(d.Chain).Name,d.Dex,char.ToUpper(d.State[0])+d.State.Substring(1),d.Discovery,d.Price,d.Proof,d.Why).Tint(2,d.State=="completo"?Theme.Cyan:d.State=="parcial"?Theme.Amber:Theme.Text3).Tip(6,d.Why)).ToList())});}
  Control BuildTri(){
   triGrid=G("Rede","Situação","Mercados","Com preço atual","Em posição","Último preço","Consultas por minuto","Descobertos","Última falha").Widths(90,190,80,110,85,100,120,95,260).Right(2,3,4,5,6,7);triGrid.Empty="Nenhuma rede.";
   triMarkets=G("Ativo","Endereço","DEX","Preço","Liquidez","Profundidade","Volume 5 min","Idade do mercado","Preço há","Leituras","Origem","Aviso").Widths(85,105,85,90,85,95,95,105,75,70,130,200).Right(3,4,5,6,7,8,9);triMarkets.Empty="Nenhum mercado nesta rede. A operação de cada rede é ligada em Configurações.";
   triPick=Choice(StudiesP2.Networks.Select(c=>(object)Chains.Find(c).Name).ToArray());triPick.SelectedIndex=0;triPick.SelectedIndexChanged+=delegate{RenderTri();};triNote=L("");
   triNodes=G("Nó da rede","Operador","Situação","Respostas","Falhas","Última resposta","Nova tentativa","Causa").Widths(150,130,130,80,70,110,110,360).Right(3,4,5,6);triNodes.Empty="Nenhum nó.";
   triOwn=new TextField(320,"Endereço https do seu nó (opcional)");triOwn.Box.UseSystemPasswordChar=true;triOwn.Box.MaxLength=500;triOwnNote=L("");
   return Stack(new Deck(true,8).AddFixed(Frame(triGrid),125,100).Add(Frame(triMarkets),1,130).AddFixed(Frame(triNodes),150,110),Strip(new Picker(triPick,190,"Rede"),triNote),Strip(triOwn,B("Usar este nó",delegate{TriOwn(triOwn.Text);},Tone.Primary),B("Retirar",delegate{TriOwn("");}),triOwnNote));
  }
  // The address leaves the field at once and is not shown again.
  internal void TriOwn(string url){
   var pick=TriPicked();if(pick==null)return;bool none=string.IsNullOrWhiteSpace(url);if(none&&OwnNode.Of(pick.Scanner.Chain)==null&&!triOwnBad)return;
   string no=OwnNode.Save(folder,pick.Scanner.Chain,url);if(no==null){triOwn.Text="";triOwnBad=false;}Notify(no!=null?"Nó próprio: "+no:none?"Nó próprio retirado":"Nó próprio guardado. A tabela mostra se ele responde",no!=null?"triangle-alert":"check",no!=null?Theme.Amber:Theme.Cyan,false);RenderTri();
  }
  NetTurns TriPicked(){return tri==null||triPick==null?null:tri.FirstOrDefault(t=>t.Scanner.Net.Name==Convert.ToString(triPick.SelectedItem));}
  void RenderTri(){
   if(triGrid==null||tri==null)return;var now=DateTime.UtcNow;
   triGrid.Sync(tri.Select(t=>{var s=t.Scanner;var h=s.Health();var all=s.Candidates();var c=s.Counts;int found;c.TryGetValue("descobertos",out found);
    return new GridRow(s.Chain,s.Net.Name,char.ToUpper(h.State[0])+h.State.Substring(1),h.Known.ToString(),all.Count(x=>x.Why==null)+" de "+all.Length,s.HeldCount.ToString(),h.LastGood==DateTime.MinValue?Fmt.None:NetSeconds((now-h.LastGood).TotalSeconds),h.PerMinute.ToString(),found.ToString(),h.LastFault??Fmt.None).Tint(1,h.State=="desligado"?Theme.Text3:h.Working?Theme.Cyan:Theme.Amber).Tip(8,h.LastFault??"Nenhuma falha nesta sessão.").Tip(6,"Só o DEX Screener, no último minuto.");}).ToList());
   var pick=TriPicked();if(pick==null)return;
   triMarkets.Sync(pick.Scanner.Candidates().OrderByDescending(x=>x.Quote==null?-1:x.Quote.Volume5??0).Take(NetScanner.Most).Select(x=>{var q=x.Quote??x.Series.LastOrDefault()??new NetQuote();var made=x.Created;
    string note=x.Why??(!x.KnownMoney?"A cotação é outro token":q.DepthUsd.HasValue?"":"Profundidade não lida");return new GridRow(x.Key.ToString(),string.IsNullOrWhiteSpace(q.Symbol)?Fmt.None:q.Symbol,Fmt.Short(x.Key.Address),x.Key.Dex,Fmt.Price(x.Quote==null?null:q.Price),Fmt.Usd(q.Liquidity),Fmt.Usd(q.DepthUsd),Fmt.Usd(q.Volume5),made.HasValue?NetMinutes((now+WorldClock.Shift-made.Value).TotalMinutes):Fmt.None,x.Quote==null?Fmt.None:NetSeconds((now-q.Received).TotalSeconds),x.Series.Length.ToString(),x.From,note).Tip(1,x.Key.Address).Tip(5,"Reserva do lado que paga, lida na cadeia: é ela que diz quanto uma ordem move o preço.").Tip(11,note);}).ToList());
   triNodes.Sync(pick.Scanner.Health().Nodes.Select(n=>new GridRow(n.Name,n.Name,n.Operator??"Você",char.ToUpper(n.State[0])+n.State.Substring(1),n.Good.ToString(),n.Bad.ToString(),n.LastGood==DateTime.MinValue?Fmt.None:NetSeconds((now-n.LastGood).TotalSeconds),n.Next.HasValue?"em "+NetSeconds(n.Next.Value):Fmt.None,n.Cause??Fmt.None).Tint(2,n.State=="respondendo"?Theme.Cyan:n.Cause==null?Theme.Text3:Theme.Amber).Tip(7,n.Cause??"Nenhuma falha em aberto.")).ToList());
   triOwnNote.Text=triOwnBad?"O endereço guardado não pôde ser lido neste computador. Guarde de novo.":OwnNode.Of(pick.Scanner.Chain)!=null?"Em uso. O endereço fica cifrado neste computador e não aparece em telas, registros ou ZIP.":"Os nós públicos gratuitos bastam. Um nó seu entra na frente deles.";
   triNote.Text="Mercados encontrados, sem filtro de compra. Quem decide é o ciclo da rede, depois da auditoria. A BNB Chain continua no scanner do agente.";
  }
  partial void TriReport(List<StudyReport> to){if(tri!=null&&tri.Any(t=>t.Scanner.Health().State!="desligado"))to.Add(new StudyReport{Front="P2-B",Title="Scanner das redes",Text=TriText()});}
  internal string TriText(){
   var b=new StringBuilder("Scanner de Solana e Ethereum. Encontra mercados e lê preços. Não compra nem vende.\r\n");foreach(var t in tri){
    var s=t.Scanner;var h=s.Health();var all=s.Candidates();b.Append("\r\n"+s.Net.Name+": "+h.State+". Regras "+s.Rules+".\r\n");if(h.State=="desligado")continue;b.Append("  Mercados: "+h.Known+". Com preço atual: "+all.Count(x=>x.Why==null)+" de "+all.Length+". Com profundidade lida: "+all.Count(x=>x.Quote!=null&&x.Quote.DepthUsd.HasValue)+". Em posição: "+s.HeldCount+".\r\n");
    b.Append("  Desde a abertura: "+string.Join("; ",s.Counts.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+" "+x.Value))+".\r\n");b.Append("  Sem mercado ainda: "+s.Curved+" na curva de lançamento, à espera da migração, e "+s.Awaiting+" que a fonte ainda não mostra.\r\n");foreach(var x in s.Delays)b.Append("  "+x+".\r\n");foreach(var g in all.Where(x=>x.Why!=null).GroupBy(x=>x.Why).OrderByDescending(g=>g.Count()).Take(5))b.Append("  Sem preço: "+g.Key+", "+g.Count()+".\r\n");
    foreach(var x in s.Exit.View(v=>v.Where(y=>y.Asked>0).Select(y=>"  Saídas em "+y.Host+": "+y.Good+" de "+y.Asked+" respostas, p95 "+NetMs(SourceHealth.Percentile(y.Latency,.95))+".\r\n").ToArray()))b.Append(x);foreach(var n in h.Nodes)b.Append("  Nó "+NodeBoard.Text(n)+".\r\n");if(h.ChainCause!=null)b.Append("  Cadeia sem resposta há "+NetSeconds(h.ChainSilentSeconds??0)+": "+h.ChainCause+(h.Degraded?". Rede degradada, sem compras novas.":".")+"\r\n");if(h.LastFault!=null)b.Append("  Última falha: "+h.LastFault+".\r\n");
   }
   b.Append("\r\nSuporte por DEX:\r\n");foreach(var d in DexCoverage.All)b.Append("  "+Chains.Find(d.Chain).Name+", "+d.Dex+": "+d.State+". "+d.Why+"\r\n");
   b.Append("\r\nLimites: a Solana entra pelas migrações da Pump.fun, lidas na rede, e pela lista de projetos divulgados. Mercados novos da Raydium, da Meteora e da Orca só entram quando são divulgados. A Ethereum entra também pelos mercados criados na Uniswap V2, V3 e V4. O DEX Screener guarda cada resposta por cerca de 30 s.\r\n");return b.ToString();
  }
  partial void TriExport(string stage){
   if(tri==null)return;foreach(var t in tri){var from=new DirectoryInfo(TriFolder(t.Scanner.Chain));if(!from.Exists)continue;string to=Path.Combine(stage,"redes-scanner",t.Scanner.Chain);Directory.CreateDirectory(to);foreach(var f in from.GetFiles("scanner-*.csv").OrderByDescending(f=>f.Name,StringComparer.Ordinal).Take(3))using(var r=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var o=File.Create(Path.Combine(to,f.Name)))r.CopyTo(o);}
  }
 }
}
