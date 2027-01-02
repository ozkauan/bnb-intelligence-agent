using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Where the fronts of round P2 meet the window. The same rules of round P1: a method that nobody wrote disappears, one that fails does not stop the others, and Tick only begins work.
 // The page of each front is a tab of the screen Redes.
 public partial class MainForm {
  partial void DeskStart();partial void DeskTick(DateTime now);partial void DeskClose();partial void DeskExport(string stage);partial void DeskReport(List<StudyReport> to);partial void DeskPage(List<StudyPage> to); // front A, the cycle
  partial void ScopeStart();partial void NetworkTick(DateTime now); // front A, the networks in every page
  partial void TriStart();partial void TriTick(DateTime now);partial void TriClose();partial void TriExport(string stage);partial void TriReport(List<StudyReport> to);partial void TriPage(List<StudyPage> to); // front B, scanner
  partial void SafeStart();partial void SafeTick(DateTime now);partial void SafeClose();partial void SafeExport(string stage);partial void SafeReport(List<StudyReport> to);partial void SafePage(List<StudyPage> to); // front C, audit
  partial void PostStart();partial void PostTick(DateTime now);partial void PostClose();partial void PostExport(string stage);partial void PostReport(List<StudyReport> to);partial void PostPage(List<StudyPage> to); // front D, review and reports
  partial void IdeaStart();partial void IdeaTick(DateTime now);partial void IdeaClose();partial void IdeaExport(string stage);partial void IdeaReport(List<StudyReport> to);partial void IdeaPage(List<StudyPage> to); // front E, hypotheses
  // Who listens starts first and closes last. The cycle starts last, when the scanner and the audit are ready, and closes first.
  void Round2Start(){Guard("P2: análise",()=>PostStart());Guard("P2: hipóteses",()=>IdeaStart());Guard("P2: segurança",()=>SafeStart());Guard("P2: scanner",()=>TriStart());Guard("P2: ciclo",()=>DeskStart());Guard("P2: telas",()=>ScopeStart());}
  void Round2Tick(DateTime now){Guard("P2: scanner",()=>TriTick(now));Guard("P2: segurança",()=>SafeTick(now));Guard("P2: ciclo",()=>DeskTick(now));Guard("P2: análise",()=>PostTick(now));Guard("P2: hipóteses",()=>IdeaTick(now));Guard("P2: telas",()=>NetworkTick(now));}
  void Round2Close(){CloseStudy("P2: ciclo",()=>DeskClose());CloseStudy("P2: scanner",()=>TriClose());CloseStudy("P2: segurança",()=>SafeClose());CloseStudy("P2: hipóteses",()=>IdeaClose());CloseStudy("P2: análise",()=>PostClose());}
  void Round2Export(string to){Guard("Exportar ciclo das redes",()=>DeskExport(to));Guard("Exportar scanner das redes",()=>TriExport(to));Guard("Exportar segurança das redes",()=>SafeExport(to));Guard("Exportar análise",()=>PostExport(to));Guard("Exportar hipóteses",()=>IdeaExport(to));}
  void Round2Reports(List<StudyReport> to){Guard("Relatório ciclo das redes",()=>DeskReport(to));Guard("Relatório scanner das redes",()=>TriReport(to));Guard("Relatório segurança das redes",()=>SafeReport(to));Guard("Relatório análise",()=>PostReport(to));Guard("Relatório hipóteses",()=>IdeaReport(to));}

  internal List<StudyPage> netPages=new List<StudyPage>();internal Sections netSections;
  Control BuildDesks(){
   Guard("P2: telas",()=>{DeskPage(netPages);TriPage(netPages);SafePage(netPages);PostPage(netPages);IdeaPage(netPages);});if(netPages.Count==0){var empty=R();SetText(empty,"Nenhuma tela nesta versão.");return Frame(empty,8);}
   netSections=new Sections(netPages.ConvertAll(p=>p.Title).ToArray(),netPages.ConvertAll(p=>p.Content).ToArray());netSections.Changed=i=>RenderDesks();return netSections;
  }
  void RenderDesks(){if(netSections==null)return;var p=netPages[netSections.Index];if(p.Render!=null)Guard("P2: tela "+p.Title,p.Render);}
 }
}
