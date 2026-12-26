using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 public partial class MainForm {
  sealed class ProfileDecision {public Token Token;public readonly Dictionary<string,string> Reasons=new Dictionary<string,string>();public readonly Dictionary<string,string> Conf=new Dictionary<string,string>();}
  readonly Dictionary<string,ProfileDecision> groups=new Dictionary<string,ProfileDecision>(StringComparer.OrdinalIgnoreCase);
  void ViewBook(string name,Action action){var old=book;var mode=overrideMode;try{book=books[name];overrideMode=name;action();}finally{book=old;overrideMode=mode;}}
  void DecisionRow(Token t,string reason){
   ProfileDecision group;if(!groups.TryGetValue(t.Address,out group)){group=new ProfileDecision{Token=t};groups[t.Address]=group;}
   string name=overrideMode??"Geral";group.Reasons[name]=reason;group.Conf[name]=Confidence(t,Stats(book,Cohort(t)));
  }
  string GroupText(ProfileDecision g){
   var reasons=PaperProfile.All.Where(p=>g.Reasons.ContainsKey(p.Name)).Select(p=>p.Short+": "+g.Reasons[p.Name]).ToArray();
   if(reasons.Length==0)return string.Join(" | ",g.Reasons.Values);
   if(g.Reasons.Values.Distinct().Count()==1)return reasons.Length+"/3 • "+g.Reasons.Values.First();
   return string.Join(" | ",reasons);
  }
  void RenderDecisionGroups(){
   decisions.Rows.Clear();
   foreach(var g in groups.Values){var t=g.Token;if(!MatchesSearch(t,marketSearch.Text))continue;string reason=GroupText(g);string conf=g.Conf.Values.Distinct().Count()==1?g.Conf.Values.First():string.Join(" | ",PaperProfile.All.Where(p=>g.Conf.ContainsKey(p.Name)).Select(p=>p.Short+": "+g.Conf[p.Name]));
    int i=decisions.Rows.Add(t.Symbol,t.Opportunity,Number(t.Risk),Number(t.NarrativeScore),t.DataCoverage+"%",conf,reason);
    var row=decisions.Rows[i];row.Tag=t;row.Cells[1].Style.ForeColor=t.Opportunity>=55?Green:Muted;row.Cells[2].Style.ForeColor=!t.Risk.HasValue?Muted:t.Risk.Value>=65?Color.Salmon:t.Risk.Value>=35?Gold:Green;
    row.Cells[6].Style.ForeColor=g.Reasons.Values.Any(x=>x.StartsWith("COMPRA VIRTUAL"))?Green:g.Reasons.Values.Any(x=>x.StartsWith("Ordem virtual")||x.StartsWith("Observando"))?Gold:g.Reasons.Values.Any(x=>x.Contains("critico"))?Red:Muted;
    row.Cells[6].ToolTipText=StudyRules.Explanation(t)+Environment.NewLine+string.Join("\n",g.Reasons.Select(x=>x.Key+": "+x.Value));row.Cells[5].ToolTipText=string.Join("\n",g.Conf.Select(x=>x.Key+": "+x.Value));row.Cells[0].ToolTipText=t.Name+" | "+t.Address+" | "+(t.MigrationEvidence??"Migracao ND");
   }
  }
  void RunPaper(){
   if(decisions==null)return;var old=FocusedToken();string address=old==null?null:old.Address;groups.Clear();
   string chosen=Convert.ToString(strategyMode.SelectedItem);
   if(autoPaper==null||!autoPaper.Checked||storageFault){if(!storageFault)SaveAll();foreach(var name in ActiveBookNames())ViewBook(name,()=>{foreach(var t in tokens.Values){string reason=storageFault?"Armazenamento bloqueado":researchOnly.Checked&&autoScan.Checked?"Pesquisa: "+(MarketReject(t)??"Setup observado, sem ordem"):"Agente pausado";DecisionRow(t,reason);if(researchOnly.Checked&&autoScan.Checked&&!storageFault)CaptureDecision(t,name,reason);}});}
   else{
    foreach(var name in books.Keys.ToArray())Guard("Ciclo de "+name,()=>InBook(name,()=>{ManageExits();if(ActiveBookNames().Contains(name))RunEntries(name);else{PendingPaper stoppedWatch;if(watches.TryGetValue(name,out stoppedWatch)){RecordOrder(stoppedWatch,"Observacao cancelada: perfil desativado","Observacao cancelada");watches.Remove(name);}if(pending!=null)RecordOrder(pending,"Ordem cancelada: perfil desativado","Ordem perdida");pending=null;}RecordEquity();SaveBook();}));
   }
   RenderDecisionGroups();ApplyOpportunitySort(address,null);RenderFunnel();SaveShadows();if(tabs.SelectedTab==diagnosticsPage)RenderDiagnostics();
  }
  void RenderFunnel(){
   if(funnelGrid==null||funnelBlocks==null||strategyMode==null)return;
   funnelGrid.Rows.Clear();funnelBlocks.Rows.Clear();var summary=new List<string>();
   foreach(var name in ActiveBookNames())ViewBook(name,()=>{
    var stages=new int[9];var blocked=new Dictionary<string,int>();
    foreach(var t in tokens.Values){stages[0]++;var gates=new Func<string>[]{()=>MarketPrefilter(t),()=>SecurityGate(t),()=>ChartGate(t),()=>BscGate(t),()=>SetupGate(t),()=>MultiEvidence.QuoteGate(t),()=>Reject(t)};
     string reason=null;for(int i=0;i<gates.Length;i++){reason=gates[i]();if(reason!=null)break;stages[i+1]++;}
     if(reason!=null){int count;blocked.TryGetValue(reason,out count);blocked[reason]=count+1;}}
    stages[8]=queues.ContainsKey(name)?1:0;
    int row=funnelGrid.Rows.Add(name,stages[0],stages[1],stages[2],stages[3],stages[4],stages[5],stages[6],stages[7],stages[8]);
    for(int i=1;i<=8;i++)funnelGrid.Rows[row].Cells[i].Style.ForeColor=stages[i-1]>0?Green:Muted;funnelGrid.Rows[row].Cells[9].Style.ForeColor=stages[8]>0?Gold:Muted;
    foreach(var item in blocked.OrderByDescending(x=>x.Value))funnelBlocks.Rows.Add(name,item.Key,item.Value);
    summary.Add(name+": "+stages[7]+" elegiveis / "+stages[0]);
   });
   funnelSummary.Text="Instantaneo: "+string.Join("  |  ",summary)+"  |  CAs unicos por perfil; observando "+watches.Count+" | fila paper "+queues.Count+".";
  }
 }
}
