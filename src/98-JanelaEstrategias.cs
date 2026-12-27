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
 public partial class MainForm {
  // ---- Strategy laboratory: the same operations with other configurations. It reads captures and records, and never writes a setting or an order.
  Grid labVariants,labOps,labSides;ComboBox labBook,labSource;Label labState,labAdvice;LabReport lab;bool labBusy;int labPick;LabCase labCase;string labIssue;
  string LabPath(){return Path.Combine(folder,"laboratorio-v1.json");}
  Task labWork;
  Control BuildStrategies(){
   Disposed+=delegate{Finish(labWork);};
   labVariants=G("Grupo","Configuração","Comparáveis","Sem desfecho","Acertos","Líquido médio","Diferença","Intervalo de 95%","Custos piores","Situação","Validação").Widths(105,185,78,84,56,84,72,115,84,190,110).Right(2,3,4,5,6,7,8,10);labVariants.Empty="Escolha a carteira e a origem das operações e execute a comparação.";
   labOps=G("Entrada","Token","Período","Original","Esta","Diferença","Saída da original","Saída desta").Widths(100,60,95,65,90,75,140,140).Right(3,4,5);labOps.Empty="As operações comparadas aparecem aqui.";
   labSides=G("Configuração","Líquido","Diferença","Como terminou").Widths(170,65,65,190).Right(1,2);labSides.Empty="Escolha uma operação para ver todas as configurações nela.";
   labBook=Choice(ProfileNames.Concat(new[]{PortfolioRules.Shared}).ToArray());labSource=Choice(LabReport.FromCaptures,LabReport.FromTrades,LabReport.FromShadow);labBook.SelectedIndex=labSource.SelectedIndex=0;
   labVariants.SelectionChanged+=delegate{if(labVariants.SelectedRows.Count>0&&labVariants.SelectedRows[0].Tag is int&&(int)labVariants.SelectedRows[0].Tag!=labPick){labPick=(int)labVariants.SelectedRows[0].Tag;RenderLabOps();}};
   labOps.SelectionChanged+=delegate{if(labOps.SelectedRows.Count>0){var c=labOps.SelectedRows[0].Tag as LabCase;if(c!=null&&c!=labCase){labCase=c;RenderLabSides();}}};
   labState=L("");labAdvice=L("");labAdvice.MaximumSize=labState.MaximumSize=new Size(Theme.S(1150),0);var low=new Deck(false,8);low.Add(Frame(labOps),1.7,420).Add(Frame(labSides),1,300);var body=new Deck(true,8);body.Add(Frame(labVariants),1.2,170).Add(low,1,150);
   return Stack(body,Strip(new Picker(labBook,190,"Carteira"),new Picker(labSource,300,"Origem"),B("Comparar configurações",RunLab,Tone.Primary,"play"),B("Exportar CSV",()=>{if(lab==null||lab.Issue!=null)Notify("Execute a comparação antes de exportar.","info",Theme.Cyan,false);else SaveCsv("bnb-laboratorio-estrategias.csv",WriteLab);},Tone.Quiet,"download"),labAdvice),Strip(labState));
  }
  string LabFolder(){return Path.Combine(folder,"laboratorio");}
  DateTime labStored=DateTime.MaxValue,labStoreNext;bool labStoring;string labStoreIssue;
  // Every 3 hours the captures leave the replay for the archive, in the background. A failure waits 10 minutes and never touches positions.
  async void LabStep(DateTime now){
   if(labStoring||closing||storageFault||now<labStoreNext)return;
   try{
    if(labStored==DateTime.MaxValue)labStored=LabArchive.Last(LabFolder());if(frames.Count==0||frames[frames.Count-1].Time-(labStored>frames[0].Time?labStored:frames[0].Time)<TimeSpan.FromHours(3)){labStoreNext=now.AddMinutes(1);return;}
    labStoring=true;var copy=frames.ToArray();var side=shadows.Concat(shadowCompleted).ToArray();var after=labStored;string dir=LabFolder();
    labWork=Task.Run(()=>{LabArchive.Save(dir,copy,side,after);LabArchive.Trim(dir,now);});await labWork;labStored=copy[copy.Length-1].Time;labStoreIssue=null;labStoreNext=now.AddMinutes(1);
   }catch(Exception e){labStoreIssue="As capturas do laboratório não foram arquivadas: "+e.Message;labStoreNext=now.AddMinutes(10);Log(labStoreIssue);}
   finally{labStoring=false;}
  }
  // The replay file keeps the damaged original beside it. It matters when it was written during the captures still in use.
  bool FramesDamaged(){string kept=FramesPath()+".corrompido";return replayIssue!=null||frames.Count>0&&File.Exists(kept)&&File.GetLastWriteTimeUtc(kept)>=frames[0].Time.ToUniversalTime();}
  LabReport.Input LabInput(){
   string name=Convert.ToString(labBook.SelectedItem);Book b;books.TryGetValue(name,out b);
   return new LabReport.Input{Book=name,Source=Convert.ToString(labSource.SelectedItem),Key=ReplayKey(),Root=DiagnosticsLog.Root,Frames=frames.ToArray(),Settings=ReplayConfig(name),Trades=b==null?new LedgerPosition[0]:Ledger.Build(b).ToArray(),Rejected=shadows.Concat(shadowCompleted).ToArray(),Looks=LoadLooks().ToArray(),Archive=LabFolder(),FramesLost=FramesDamaged()};
  }
  void RunLab(){RunLab(false);}
  // The risk study starts from the same comparison, so that both always describe the same operations.
  async void RunLab(bool deep){
   if(labBusy)return;labBusy=true;labIssue=null;RenderStrategies();
   try{
    var input=LabInput();LabRisk study=null;var done=await Task.Run(()=>{var r=LabReport.Run(input,()=>closing);if(deep&&r!=null&&r.Issue==null)study=LabRisk.Of(r,()=>closing);return r;});if(closing||IsDisposed||done==null)return;
    lab=done;labRisk=study;labPick=done.Chosen;labCase=null;if(done.Issue==null&&done.Chosen>0)KeepLook(done);
   }catch(Exception e){labIssue="A comparação falhou: "+e.Message;}
   finally{labBusy=false;}
   RenderStrategies();
  }
  // Only the validations already seen are kept, so that looking many times makes the limit stricter instead of finding luck.
  List<LabLook> LoadLooks(){try{return Recover(LabPath(),"Laboratório",x=>{var a=js.Deserialize<List<LabLook>>(x);if(a==null||a.Any(l=>l==null||l.Key==null))throw new Exception("Laboratorio invalido");foreach(var l in a){l.To=l.To.ToUniversalTime();l.Cut=l.Cut.ToUniversalTime();l.From=l.From.ToUniversalTime();}return a;})??new List<LabLook>();}catch(Exception e){labIssue="O registro das validações anteriores não pôde ser lido: "+e.Message;return new List<LabLook>();}}
  void KeepLook(LabReport r){
   var all=LoadLooks();if(labIssue!=null||all.Any(l=>l.Key==r.Mark&&Math.Abs((l.To-r.To).TotalSeconds)<1))return;all.Add(r.Look());if(all.Count>500)all.RemoveRange(0,all.Count-500);try{Atomic(LabPath(),js.Serialize(all));}catch(Exception e){labIssue="O registro desta validação não foi gravado: "+e.Message;}
  }
  static string Cents(double? v){return v.HasValue?Fmt.Signed(v):Fmt.None;}
  void RenderStrategies(){RenderSizes();RenderRisk_();
   if(labVariants==null||!Showing("Laboratório")||labPages.Index!=7)return;
   var r=lab;labAdvice.ForeColor=Theme.Text2;labState.ForeColor=Theme.Text3;
   if(labBusy){labAdvice.Text="Comparando em segundo plano…";return;}if(labIssue!=null){labAdvice.Text=labIssue;labAdvice.ForeColor=Theme.Amber;}
   if(r==null){if(labIssue==null)labAdvice.Text="Simulação sobre capturas deste PC. Sugere, mas nunca altera a estratégia.";labState.Text=LabRules;return;}
   if(r.Issue!=null){labVariants.Sync(new GridRow[0]);labOps.Sync(new GridRow[0]);labSides.Sync(new GridRow[0]);if(labIssue==null){labAdvice.Text=r.Issue;labAdvice.ForeColor=Theme.Amber;}labState.Text=LabRules;return;}
   labVariants.Sync(r.Variants.Select((v,i)=>{
    var s=r.Develop[i];var second=r.Validate[i];bool any=s.Pairs>0;string state=i>0&&i==r.Chosen?"Escolhida para validar":r.State(i);
    var row=new GridRow(i,v.Group,v.Name,s.Pairs,s.Unknown,s.Entered==0?Fmt.None:Fmt.Pct(100.0*s.Wins/s.Entered,0),any?Cents(s.Mean):Fmt.None,i==0||!any?Fmt.None:Cents(s.DiffMean),i==0||s.Groups<2||s.Changed==0?Fmt.None:Cents(s.Low)+" a "+Cents(s.High),any?Cents(s.WorseMean):Fmt.None,state,second==null?"Oculta":second.Pairs==0?"Sem dados":Cents(i==0?second.Mean:second.DiffMean)+" ("+second.Pairs+")");
    if(any){row.Tint(5,Sign(s.Mean)).Tint(8,Sign(s.WorseNet));if(i>0)row.Tint(6,Sign(s.DiffMean));}else row.Key(5,double.MinValue);
    row.Key(2,s.Pairs).Tip(9,state).Tip(10,second==null?"A validação só é mostrada para a configuração escolhida no desenvolvimento. Ver todas e ficar com a melhor seria sobreajuste.":i==0?"Resultado líquido médio da original na validação.":"Diferença média para a original na validação. Intervalo: "+Cents(second.Low)+" a "+Cents(second.High)+". Chance de surgir por acaso: "+(second.P*100).ToString("0.0",CultureInfo.GetCultureInfo("pt-BR"))+"%.");
    row.Tint(9,i>0&&i==r.Chosen?Theme.Cyan:state.StartsWith("Amostra",StringComparison.Ordinal)||state=="Sem dados"?Theme.Amber:Theme.Text2);return row;}).ToArray());
   if(labIssue==null){labAdvice.Text=r.Verdict+". "+r.Advice;labAdvice.ForeColor=r.Verdict=="Candidata a nova coleta"?Theme.Green:Theme.Amber;}
   labState.Text=Names.Label(r.Book)+", "+r.Source.ToLowerInvariant()+". Desenvolvimento de "+r.From.ToLocalTime().ToString("dd/MM HH:mm")+" a "+r.Cut.ToLocalTime().ToString("dd/MM HH:mm")+", "+r.Cases.Count(c=>c.Part==0)+" operações. Validação até "+r.To.ToLocalTime().ToString("dd/MM HH:mm")+", "+r.Cases.Count(c=>c.Part==1)+". Fora dos dois períodos: "+r.Border+". Sem cotação: "+r.NoQuote+". Validações já vistas: "+r.Looks+". Registros de narrativa: "+(r.Stories==0?"nenhum":r.Stories.ToString())+"."+(r.BadFiles>0?" Arquivos de captura ilegíveis: "+r.BadFiles+".":"")+(r.Absent>0?" Arquivos de captura ausentes: "+r.Absent+".":"")+(labStoreIssue==null?"":" "+labStoreIssue)+(r.RecordedGap.HasValue?" A original simulada difere do resultado registrado em média "+Fmt.Money(r.RecordedGap.Value)+" ("+r.RecordedPairs+" operações).":"")+" "+LabRules;
   RenderLabOps();
  }
  const string LabRules="Resultados líquidos simulados, com gás, taxa, desvio, impostos e impacto. Cada operação é isolada, sem limites de saldo ou de posições. Não indica lucro futuro.";
  static string PartName(LabCase c){return c.Part==0?"Desenvolvimento":c.Part==1?"Validação":"Fora";}
  // The operations of the validation show the other configuration only for the chosen one, for the same reason of the table above.
  bool LabHidden(LabCase c,int v){return c.Part==1&&v!=0&&v!=lab.Chosen;}
  void RenderLabOps(){
   if(lab==null||lab.Issue!=null)return;int v=labPick;labOps.Sync(lab.Cases.OrderByDescending(c=>c.Signal).Take(500).Select(c=>{
    var a=c.Base[0];bool hide=LabHidden(c,v);var b=c.Base[v];double? diff=!hide&&a.Known&&b.Known?b.Net-a.Net:(double?)null;
    return new GridRow(c,c.Signal.ToLocalTime().ToString("dd/MM HH:mm"),c.Symbol,PartName(c),a.Known?Cents(a.Net):Fmt.None,hide?"Oculta":b.Known?Cents(b.Net):Fmt.None,Cents(diff),a.Text,hide?"Oculta na validação":b.Text).Key(0,c.Signal.Ticks).Tint(3,Sign(a.Net)).Tint(4,hide?Theme.Text3:Sign(b.Net)).Tint(5,Sign(diff)).Tip(6,a.Text).Tip(7,hide?"":b.Text);}).ToArray());
   if(labCase==null||!lab.Cases.Contains(labCase))labCase=lab.Cases.OrderByDescending(c=>c.Signal).FirstOrDefault();RenderLabSides();
  }
  void RenderLabSides(){
   if(lab==null||labCase==null){labSides.Sync(new GridRow[0]);return;}var c=labCase;labSides.Sync(lab.Variants.Select((x,i)=>{var o=c.Base[i];bool hide=LabHidden(c,i);double? diff=i>0&&!hide&&o.Known&&c.Base[0].Known?o.Net-c.Base[0].Net:(double?)null;return new GridRow(i,x.Name,hide?"Oculta":o.Known?Cents(o.Net):Fmt.None,Cents(diff),hide?"Oculta na validação":o.Text).Tint(1,hide?Theme.Text3:Sign(o.Net)).Tint(2,Sign(diff)).Tip(3,hide?"":o.Text);}).ToArray());
  }
  // One line per operation and configuration, with what was known and what was not. Hidden validations stay hidden here too.
  void WriteLab(string path){
   var r=lab;var s=new StringBuilder("origem,carteira,periodo,sinal_utc,ca,par,token,configuracao,estado,motivo,entrada_utc,saida_utc,liquido_usd,liquido_custos_piores_usd,original_usd,registrado_usd").AppendLine();
   foreach(var c in r.Cases)for(int i=0;i<r.Variants.Count;i++){var o=c.Base[i];bool hide=LabHidden(c,i);object none=null;
    s.AppendLine(string.Join(",",new object[]{r.Source,r.Book,PartName(c),c.Signal,c.Address,c.Pair,c.Symbol,r.Variants[i].Id,hide?"Oculta na validacao":o.State.ToString(),hide?"":o.Why,hide||o.State!=LabState.Closed?none:o.Entry,hide||o.State!=LabState.Closed?none:o.Exit,hide||!o.Known?none:o.Net,hide||!c.Worse[i].Known?none:c.Worse[i].Net,c.Base[0].Known?c.Base[0].Net:none,c.Recorded}.Select(DiagnosticsLog.Cell)));}
   File.WriteAllText(path,s.ToString(),new UTF8Encoding(true));
  }
 }
}
