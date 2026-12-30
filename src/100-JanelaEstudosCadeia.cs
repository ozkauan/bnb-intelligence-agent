using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Where the studies of on-chain safety and learning data meet the window. Each front writes its own partial methods in its own files; a method that nobody
 // wrote disappears when the program is compiled. The engine calls none of them.
 public partial class MainForm {
  // Start: once, when the window is built. Tick: once a second in the thread of the window, so it must only begin work and give the slow part to Task.Run.
  // Close: before the logs close. Export: adds files to the folder of the diagnostic. Report: one text for the page of the laboratory.
  partial void RiskStart();partial void RiskTick(DateTime now);partial void RiskClose();partial void RiskExport(string stage);partial void RiskReport(List<StudyReport> to); // front A
  partial void WalletStart();partial void WalletTick(DateTime now);partial void WalletClose();partial void WalletExport(string stage);partial void WalletReport(List<StudyReport> to); // front B
  partial void AccessStart();partial void AccessTick(DateTime now);partial void AccessClose();partial void AccessExport(string stage);partial void AccessReport(List<StudyReport> to); // front C
  partial void DataStart();partial void DataTick(DateTime now);partial void DataClose();partial void DataExport(string stage);partial void DataReport(List<StudyReport> to); // front D

  // Files of the studies, apart from the wallets and from the settings of the agent. One folder for each front.
  internal string StudyFolder(string front){string path=Path.Combine(folder,"estudos-cadeia",front);Directory.CreateDirectory(path);return path;}
  Timer chainTimer;Grid indicatorGrid;RichTextBox chainStudyText;ComboBox chainStudyPick;bool chainStudiesClosed;
  // The access starts first, because the others may ask through it from their first step.
  void StartChainStudies(){
   if(chainTimer!=null)return;Studies.Use(Prefs.Studies);Moments.Find=ca=>{Token t;return ca!=null&&tokens.TryGetValue(ca,out t)?t:null;};
   Guard("Estudos: acesso",()=>AccessStart());Guard("Estudos: risco",()=>RiskStart());Guard("Estudos: carteiras",()=>WalletStart());Guard("Estudos: dados",()=>DataStart());RoundStart();
   chainTimer=new Timer{Interval=1000};chainTimer.Tick+=delegate{ChainStudiesTick(DateTime.UtcNow);};chainTimer.Start();FormClosing+=delegate{CloseChainStudies();};Disposed+=delegate{chainTimer.Dispose();CloseChainStudies();};
  }
  internal void ChainStudiesTick(DateTime now){if(closing||chainStudiesClosed)return;Guard("Estudos: acesso",()=>AccessTick(now));Guard("Estudos: risco",()=>RiskTick(now));Guard("Estudos: carteiras",()=>WalletTick(now));Guard("Estudos: dados",()=>DataTick(now));RoundTick(now);}
  void CloseChainStudies(){if(chainStudiesClosed)return;chainStudiesClosed=true;chainTimer.Stop();RoundClose();CloseStudy("Estudos: dados",()=>DataClose());CloseStudy("Estudos: carteiras",()=>WalletClose());CloseStudy("Estudos: risco",()=>RiskClose());CloseStudy("Estudos: acesso",()=>AccessClose());}
  // The window may already be gone here. Guard writes in the text of the window, and on Windows that would throw again and stop the program.
  internal void CloseStudy(string what,Action close){try{close();}catch(Exception e){try{Crash(what,e);if(!IsDisposed&&!logs.IsDisposed)Log(what+": falha ao fechar. "+e.Message);}catch(Exception){}}}
  void ExportChainStudies(string stage){string to=Path.Combine(stage,"estudos-cadeia");Directory.CreateDirectory(to);Guard("Exportar acesso",()=>AccessExport(to));Guard("Exportar risco",()=>RiskExport(to));Guard("Exportar carteiras",()=>WalletExport(to));Guard("Exportar dados",()=>DataExport(to));RoundExport(to);if(Directory.GetFileSystemEntries(to).Length==0)Directory.Delete(to);}
  internal List<StudyReport> ChainReports(){var list=new List<StudyReport>();Guard("Relatório risco",()=>RiskReport(list));Guard("Relatório carteiras",()=>WalletReport(list));Guard("Relatório acesso",()=>AccessReport(list));Guard("Relatório dados",()=>DataReport(list));RoundReports(list);return list;}

  // ---- Settings: one switch for each study
  Control[] StudySwitches(bool round){return Studies.All.Where(s=>s.Front.StartsWith("P1",StringComparison.Ordinal)==round).Select(s=>{var key=s.Key;var x=PrefToggle(s.Title,()=>Studies.On(key),on=>{Prefs.Studies[key]=on;Studies.Use(Prefs.Studies);});tips.SetToolTip(x,s.Note);return (Control)x;}).ToArray();}
  readonly ToolTip tips=new ToolTip();

  // ---- Laboratory: the texts of the studies
  Control BuildChainStudies(){chainStudyText=R();chainStudyPick=Choice();chainStudyPick.SelectedIndexChanged+=delegate{ShowChainStudy();};return Stack(Frame(chainStudyText,8),Strip(new Picker(chainStudyPick,330,"Relatório"),LearnButton(),L("Estudos em observação. Nada aqui compra, vende ou muda uma regra.")));}
  List<StudyReport> chainTexts=new List<StudyReport>();
  void RenderChainStudies(){if(chainStudyPick==null)return;chainTexts=ChainReports();var names=chainTexts.Select(r=>r.Title).ToArray();if(!names.SequenceEqual(chainStudyPick.Items.Cast<object>().Select(Convert.ToString))){object was=chainStudyPick.SelectedItem;chainStudyPick.Items.Clear();chainStudyPick.Items.AddRange(names);if(names.Length>0)chainStudyPick.SelectedItem=was!=null&&names.Contains(Convert.ToString(was))?was:names[0];}ShowChainStudy();}
  void ShowChainStudy(){var r=chainTexts.FirstOrDefault(x=>x.Title==Convert.ToString(chainStudyPick.SelectedItem));SetText(chainStudyText,r==null?"Nenhum estudo tem relatório ainda. As opções ficam em Configurações.":r.Text);}

  // ---- Investigator: every indicator of the token, with where it came from
  Control BuildIndicators(){indicatorGrid=G("Indicador","Valor","Natureza","Fonte","Conhecido","Cobertura","Confiança","Limitação ou motivo").Widths(175,125,155,85,75,70,75,198);indicatorGrid.Empty="Nenhum indicador para este token. Os estudos ficam em Configurações e vêm desligados.";return Frame(indicatorGrid);}
  void RenderIndicators(Token t){if(indicatorGrid!=null)indicatorGrid.Sync(t==null||!PublicApi.IsAddress(t.Address)?new List<GridRow>():IndicatorRows(ReadingBoard.At(AssetKey.Of(t),DateTime.UtcNow)));}
  // The name that a person reads. The key stays in the files.
  internal static string Title(string key){
   foreach(var x in new[]{"_pct| (%)","_usd| (US$)","_min| (min)","_utc|","_n|","_s| (s)","_x|"}){int cut=x.IndexOf('|');if(key.EndsWith(x.Substring(0,cut),StringComparison.Ordinal)){key=key.Substring(0,key.Length-cut)+x.Substring(cut+1);break;}}
   key=key.Replace('_',' ');return key.StartsWith("lp ",StringComparison.Ordinal)?"LP "+key.Substring(3):char.ToUpperInvariant(key[0])+key.Substring(1);
  }
  internal static List<GridRow> IndicatorRows(IEnumerable<StudyReading> all){
   return all.Select(i=>{string note=i.Has?i.Limits??"":i.Why;string value=!i.Has?Fmt.None:i.Text!=null?Names.Human(i.Text):i.Key.EndsWith("_pct",StringComparison.Ordinal)?Fmt.Pct(i.Value,1):i.Value.Value.ToString("#,0.##");
    var row=new GridRow(i.Key,Title(i.Key),value,i.StateName,i.Source??Fmt.None,Fmt.Ago(i.KnownAt),i.Coverage.HasValue?Fmt.Pct(i.Coverage*100,0):Fmt.None,i.TrustName,note).Tint(2,i.State==ReadingState.Proven?Theme.Cyan:i.Has?Theme.Text2:Theme.Text3).Tint(7,Theme.Text2);
    if(!i.Has)row.Tint(1,Theme.Text3);if(note.Length>40)row.Tip(7,note);return row;}).ToList();
  }
 }
}
