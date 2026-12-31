using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Where the execution study meets the window. The engine reads nothing of this file.
 public partial class MainForm {
  const string ExecListener="execucao";ExecStudy exec;bool execHears,execBusy;internal Task execTask,execLoad;RichTextBox execText;string execSizes;List<ExecOp> execOps;Dictionary<string,ExecOp> execById;DateTime execMade;string execState;
  bool ExecOn{get{return Studies.On(StudiesP1.Fills);}}
  partial void ExecStart(){exec=new ExecStudy(StudyFolder("execucao"));ExecBook.Of=ExecOf;ExecRead();}
  // The saved measures are read once, in the background, and only when the study is on. Who needs them before the end waits.
  void ExecRead(bool wait=false){if(!ExecOn)return;if(execLoad==null){var study=exec;execLoad=Task.Run(()=>study.Load());}if(wait)try{execLoad.Wait();}catch(AggregateException e){if(exec.Fault==null)exec.Fault="medidas guardadas sem leitura: "+e.InnerException.GetType().Name;}}
  partial void ExecTick(DateTime now){
   if(exec==null)return;if(!ExecOn){if(execHears)ExecStop();return;}
   if(!execHears){ExecRead();if(!execLoad.IsCompleted)return;execHears=true;Moments.Listen(ExecListener,exec.Hear);}
   if(!execBusy&&Studies.On(StudiesP1.FillsChain)){
    var f=exec.NextPool(now);if(f!=null){string no=SpareChain.Now.Refusal(StudiesP1.FillsChain);if(no!=null)exec.Skip(f,no);else{execBusy=true;var study=exec;execTask=Task.Run(()=>study.ReadPool(f)).ContinueWith(t=>{execBusy=false;});}}
   }
   if(!storageFault)ExecDone(exec.Close(now,ExecTrade));
  }
  void ExecStop(){Moments.Silence(ExecListener);execHears=false;ExecDone(exec.Close(DateTime.UtcNow,ExecTrade,true));}
  // The trade that the wallet wrote for the order that was heard.
  Trade ExecTrade(ExecFill f){Book b;return f.Wallet==null||!books.TryGetValue(f.Wallet,out b)?null:b.History.Where(t=>t.FillPrice==f.Price&&(t.Side==Ledger.Purchase)==f.Buy&&string.Equals(t.Address,f.Ca,StringComparison.OrdinalIgnoreCase)&&Math.Abs((t.Time.ToUniversalTime()-f.Moment).TotalSeconds)<3).OrderBy(t=>Math.Abs((t.Time.ToUniversalTime()-f.Moment).Ticks)).FirstOrDefault();}
  void ExecDone(List<KeyValuePair<ExecFill,Trade>> made){
   if(made.Count==0)return;execMade=DateTime.MinValue;foreach(var x in made)DiagnosticsLog.Write("execucao_medidas","carteira,lado,ca,par,ordem_utc,preco_da_ordem,preco_medido,segundos_depois,fonte,sem_medida,liquidez_lida_usd,bloco,sem_reservas",x.Key.Wallet,x.Key.Buy?"compra":"venda",x.Key.Ca,x.Key.Pair,x.Key.Moment,x.Key.Price,x.Key.Fill,x.Key.After,x.Key.Source,x.Key.Why,x.Key.Pool==null?(double?)null:2*x.Key.Pool.Usd,x.Key.Block,x.Key.PoolWhy);
   foreach(var t in made.Where(x=>x.Value.OutcomePnl.HasValue&&x.Value.PositionId!=null).Select(x=>x.Value.PositionId).Distinct()){var o=ExecOf(t);if(o!=null)DiagnosticsLog.Write("execucao_simulada",ExecStudy.Header,ExecStudy.Cells(o));}
  }
  // Made again only when a wallet or a measure changed.
  internal List<ExecOp> ExecOps(){
   ExecRead(true);
   string state=string.Join("|",books.Select(b=>b.Key+b.Value.History.Count+(b.Value.History.Count>0?ExecFill.KeyOf(b.Value.History[b.Value.History.Count-1]):"")))+exec.Count;
   if(execOps==null||execMade==DateTime.MinValue||state!=execState){execOps=exec.Operations(books);execById=execOps.Where(o=>o.Position!="").GroupBy(o=>o.Position).ToDictionary(g=>g.Key,g=>g.Last());execMade=DateTime.UtcNow;execState=state;}return execOps;
  }
  internal ExecOp ExecOf(string position){if(exec==null||!ExecOn||string.IsNullOrEmpty(position))return null;ExecOps();ExecOp o;return execById.TryGetValue(position,out o)?o:null;}
  partial void ExecClose(){if(exec==null)return;if(execHears)ExecStop();ExecBook.Of=position=>null;}

  internal List<ExposureGroup> ExecExposure(DateTime now){
   var lots=new List<HeldLot>();foreach(var b in books)foreach(var p in b.Value.Positions){var t=PositionQuote(p);bool fresh=t!=null&&t.Seen!=DateTime.MinValue&&now-t.Seen<TimeSpan.FromMinutes(2);lots.Add(new HeldLot{Wallet=b.Key,Chain=Chains.Bsc,Address=(p.Address??"").ToLowerInvariant(),Pair=(p.EntryPair??"").ToLowerInvariant(),Dex=p.EntryDex,Tokens=p.Qty,Cost=p.Cost,Price=fresh?t.Price:null,Liquidity=fresh?t.Liquidity:null,SellTax=fresh?t.EffectiveSellTax:null});}
   return JointRisk.Of(lots);
  }

  string ExecLostText(){var l=ExecLost.Of(books.Values);return l.All==0?"":"Ordens da fila que não viraram compra, entre as que a carteira ainda guarda: "+l.All+". Preço subiu além do desvio: "+l.Rose+", que na rede pagariam "+ExecUsd(l.GasUsd).Trim()+" de gas, fora da soma. Preço caiu além do desvio: "+l.Fell+", que na rede teriam comprado.\n";}
  static readonly CultureInfo ExecPt=CultureInfo.GetCultureInfo("pt-BR");
  static string ExecUsd(double v){return (Math.Abs(v)<.00005?0:v).ToString("+0.0000;-0.0000;0.0000",ExecPt).PadLeft(12);}
  internal string ExecSummaryText(){
   var s=ExecSummary.Of(ExecOps());var b=new StringBuilder();b.Append("PnL DAS CARTEIRAS E PnL EXPERIMENTAL   /   regras "+ExecRules.Version+"\nNenhum número daqui muda saldo, ordem ou decisão.\n\n");
   b.Append("Operações encerradas: "+s.All+". Comparadas: "+s.Known+".\n");if(s.Apart>0)b.Append("Fora da soma porque o recálculo não confere com a carteira: "+s.Apart+".\n");foreach(var x in s.Why.OrderByDescending(x=>x.Value))b.Append("Sem comparação: "+x.Value+", "+x.Key+".\n");
   if(s.Known==0){b.Append("\nAinda não há operação com os dados necessários.\n");return b.ToString();}
   b.Append("Ordens com preço medido: "+s.Measured+" de "+s.Orders+". Nas outras, fica o desvio fixo do agente.\nOperações com reservas lidas em todas as ordens: "+s.Pools+" de "+s.Known+".\n\n");
   b.Append("PnL com o cálculo do agente   "+ExecUsd(s.Engine)+"\n");for(int i=0;i<s.Parts.Length;i++)b.Append("  "+ExecAccount.Names[i].PadRight(28)+ExecUsd(s.Parts[i])+"\n");
   b.Append("PnL experimental              "+ExecUsd(s.Net)+"\n  se o preço da nossa compra ficar no pool até a venda"+ExecUsd(s.Stays)+"\n  com rede cheia e uma tentativa perdida por ordem    "+ExecUsd(s.Hard)+"\n");
   if(s.OverBuy+s.OverSell>0)b.Append("\nOrdens que receberiam menos que o desvio configurado permite, pelo preço que andou ou pelas outras carteiras: "+s.OverBuy+" de compra e "+s.OverSell+" de venda. Com esse limite, a troca seria revertida e pagaria o gas.\n");if(s.Beyond>0)b.Append("Operações em que a troca passou da faixa lida de um pool V3: "+s.Beyond+". O impacto pode ser maior.\n");
   if(s.Known<BookStats.Enough)b.Append("\nAmostra pequena: menos de "+BookStats.Enough+" operações.\n");return b.ToString();
  }
  internal static string ExecSizesText(){
   var b=new StringBuilder("ENTRADAS DE US$ 5 A US$ 1.000 EM CENÁRIOS ISOLADOS\nResultado em % da entrada, pool PancakeSwap V2 de US$ 50.000, imposto zero. A entrada do agente continua a configurada.\nO desvio fixo de 1% por lado está em todos, menos nos dois em que o preço anda até a ordem entrar: neles, o preço medido fica no lugar.\n\n");var m=ExecMarket.All[0];
   b.Append("Cenário".PadRight(56)+string.Concat(ExecTable.Sizes.Select(a=>a.ToString("0",ExecPt).PadLeft(8)))+"\n");foreach(var s in ExecScene.All)b.Append(s.Name.PadRight(56)+string.Concat(ExecTable.Sizes.Select(a=>(ExecTable.One(m,s,50000,a).Net/a*100).ToString("0.00",ExecPt).PadLeft(8)))+"\n");
   var three=ExecScene.All.Single(s=>s.Wallets>1);b.Append("  média das três carteiras".PadRight(56)+string.Concat(ExecTable.Sizes.Select(a=>(ExecTable.Mean(m,three,50000,a)/a*100).ToString("0.00",ExecPt).PadLeft(8)))+"\n");
   b.Append("\nPreço parado, por rede e pool:\n");foreach(var x in ExecMarket.All)foreach(double l in ExecTable.Pools)b.Append((x.Name+", US$ "+l.ToString("#,0",ExecPt)).PadRight(56)+string.Concat(ExecTable.Sizes.Select(a=>(ExecTable.One(x,ExecScene.All[0],l,a).Net/a*100).ToString("0.00",ExecPt).PadLeft(8)))+"\n");return b.ToString();
  }
  internal string ExecExposureText(DateTime now){
   var all=ExecExposure(now);var b=new StringBuilder("RISCO SOMADO DAS CARTEIRAS\n");if(all.Count==0)return b.Append("Nenhuma posição aberta.\n").ToString();Func<double?,string> v=x=>x.HasValue?x.Value.ToString("0.00",ExecPt):"desconhecido";
   b.Append("Antes do gas. \"Juntas\" é o que sobra se todas venderem no mesmo bloco.\n\n"+"Grupo".PadRight(24)+"carteiras".PadLeft(10)+"custo".PadLeft(12)+"separadas".PadLeft(14)+"juntas".PadLeft(14)+"\n");
   foreach(var g in all.Where(g=>g.Kind!=JointRisk.ByPool||g.Wallets>1).Take(40)){string name=g.Kind==JointRisk.All?"Total":g.Kind==JointRisk.ByChain?"Rede "+g.Key:(g.Kind==JointRisk.ByAsset?"Token ":"Pool ")+Fmt.Short(g.Key.Split('|').Last());b.Append(name.PadRight(24)+g.Wallets.ToString().PadLeft(10)+v(g.Cost).PadLeft(12)+v(g.Alone).PadLeft(14)+v(g.Joined).PadLeft(14)+"\n");}return b.ToString();
  }
  string ExecText(DateTime now){
   if(exec==null)return "O estudo ainda não começou.";if(!ExecOn)return "Desligado. Ligue em Configurações: \"Execução simulada com custos completos\".\n\n"+(execSizes=execSizes??ExecSizesText());
   string note="Medidas em andamento "+exec.Open+", guardadas "+exec.Count+(exec.Lost+exec.Orphans>0?", perdidas "+(exec.Lost+exec.Orphans):"")+(exec.Damaged>0?", linhas danificadas ignoradas "+exec.Damaged:"")+(exec.Fault==null?"":". "+exec.Fault)+".\nReservas do pool: "+(!Studies.On(StudiesP1.FillsChain)?"leitura desligada":(SpareChain.Now.Refusal(StudiesP1.FillsChain)??"leitura disponível")+", lidas "+exec.Reads+", sem leitura "+exec.Refused)+".\n";
   return ExecSummaryText()+"\n"+ExecLostText()+note+"\n"+ExecExposureText(now)+"\n"+(execSizes=execSizes??ExecSizesText());
  }
  partial void ExecPage(List<StudyPage> to){execText=R();execText.WordWrap=false;to.Add(new StudyPage{Title="Execução",Content=Frame(execText,8),Render=()=>SetText(execText,ExecText(DateTime.UtcNow))});}
  partial void ExecReport(List<StudyReport> to){if(exec!=null&&ExecOn)to.Add(new StudyReport{Front="P1-D",Title="Execução simulada",Text=ExecText(DateTime.UtcNow)});}
  partial void ExecExport(string stage){if(exec==null||!ExecOn)return;using(var w=new StreamWriter(Path.Combine(stage,"execucao_simulada.csv"),false,new UTF8Encoding(true))){w.WriteLine(ExecStudy.Header);foreach(var o in ExecOps())w.WriteLine(string.Join(",",ExecStudy.Cells(o).Select(DiagnosticsLog.Cell)));}File.WriteAllText(Path.Combine(stage,"execucao_simulada.txt"),ExecText(DateTime.UtcNow).Replace("\n","\r\n"),new UTF8Encoding(true));}
 }
}
