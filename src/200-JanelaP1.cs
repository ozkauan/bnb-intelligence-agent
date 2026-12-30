using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // One page of a front inside Laboratory, Experiments. Render runs only while the page is on the screen, about every cycle of the scanner and when it is opened.
 public sealed class StudyPage {public string Title;public Control Content;public Action Render;}
 // Where the studies of round P1 meet the window. Like in round P0: a method that nobody wrote disappears when the program is compiled, and the engine calls none of them.
 public partial class MainForm {
  partial void QuoteStart();partial void QuoteTick(DateTime now);partial void QuoteClose();partial void QuoteExport(string stage);partial void QuoteReport(List<StudyReport> to);partial void QuotePage(List<StudyPage> to); // front A
  partial void ScoutStart();partial void ScoutTick(DateTime now);partial void ScoutClose();partial void ScoutExport(string stage);partial void ScoutReport(List<StudyReport> to);partial void ScoutPage(List<StudyPage> to); // front B
  partial void CaseStart();partial void CaseTick(DateTime now);partial void CaseClose();partial void CaseExport(string stage);partial void CaseReport(List<StudyReport> to);partial void CasePage(List<StudyPage> to); // front C
  partial void ExecStart();partial void ExecTick(DateTime now);partial void ExecClose();partial void ExecExport(string stage);partial void ExecReport(List<StudyReport> to);partial void ExecPage(List<StudyPage> to); // front D
  partial void NetStart();partial void NetTick(DateTime now);partial void NetClose();partial void NetExport(string stage);partial void NetReport(List<StudyReport> to);partial void NetPage(List<StudyPage> to); // front E
  partial void ForensicStart();partial void ForensicTick(DateTime now);partial void ForensicClose();partial void ForensicExport(string stage);partial void ForensicReport(List<StudyReport> to);partial void ForensicPage(List<StudyPage> to); // front F
  partial void ModelStart();partial void ModelTick(DateTime now);partial void ModelClose();partial void ModelExport(string stage);partial void ModelReport(List<StudyReport> to);partial void ModelPage(List<StudyPage> to); // front G

  void RoundStart(){
   LogTaps.Listen("acesso web","api_health",v=>{var web=SpareWeb.Now as SpareWeb;if(web!=null)web.Heard(v);});
   Guard("P1: cotações",()=>QuoteStart());Guard("P1: scanner",()=>ScoutStart());Guard("P1: redes",()=>NetStart());Guard("P1: operações",()=>CaseStart());Guard("P1: execução",()=>ExecStart());Guard("P1: forense",()=>ForensicStart());Guard("P1: modelos",()=>ModelStart());Round11Start();
  }
  void RoundTick(DateTime now){Guard("P1: cotações",()=>QuoteTick(now));Guard("P1: scanner",()=>ScoutTick(now));Guard("P1: redes",()=>NetTick(now));Guard("P1: operações",()=>CaseTick(now));Guard("P1: execução",()=>ExecTick(now));Guard("P1: forense",()=>ForensicTick(now));Guard("P1: modelos",()=>ModelTick(now));Round11Tick(now);}
  void RoundClose(){Round11Close();CloseStudy("P1: modelos",()=>ModelClose());CloseStudy("P1: forense",()=>ForensicClose());CloseStudy("P1: execução",()=>ExecClose());CloseStudy("P1: operações",()=>CaseClose());CloseStudy("P1: redes",()=>NetClose());CloseStudy("P1: scanner",()=>ScoutClose());CloseStudy("P1: cotações",()=>QuoteClose());LogTaps.Silence("acesso web");}
  void RoundExport(string to){Guard("Exportar cotações",()=>QuoteExport(to));Guard("Exportar scanner",()=>ScoutExport(to));Guard("Exportar redes",()=>NetExport(to));Guard("Exportar operações",()=>CaseExport(to));Guard("Exportar execução",()=>ExecExport(to));Guard("Exportar forense",()=>ForensicExport(to));Guard("Exportar modelos",()=>ModelExport(to));Round11Export(to);}
  void RoundReports(List<StudyReport> to){Guard("Relatório cotações",()=>QuoteReport(to));Guard("Relatório scanner",()=>ScoutReport(to));Guard("Relatório redes",()=>NetReport(to));Guard("Relatório operações",()=>CaseReport(to));Guard("Relatório execução",()=>ExecReport(to));Guard("Relatório forense",()=>ForensicReport(to));Guard("Relatório modelos",()=>ModelReport(to));Round11Reports(to);}

  // ---- Laboratory, Experiments
  internal List<StudyPage> roundPages=new List<StudyPage>();internal Sections roundSections;
  Control BuildRound(){
   Guard("P1: telas",()=>{QuotePage(roundPages);ScoutPage(roundPages);CasePage(roundPages);ExecPage(roundPages);NetPage(roundPages);ForensicPage(roundPages);ModelPage(roundPages);});
   if(roundPages.Count==0){var empty=R();SetText(empty,"Nenhum experimento tem tela nesta versão. Os relatórios ficam em Segurança e dados.");return Frame(empty,8);}
   roundSections=new Sections(roundPages.Select(p=>p.Title).ToArray(),roundPages.Select(p=>p.Content).ToArray());roundSections.Changed=i=>RenderRound();return roundSections;
  }
  void RenderRound(){if(roundSections==null)return;var p=roundPages[roundSections.Index];if(p.Render!=null)Guard("P1: tela "+p.Title,p.Render);}
 }
}
