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
  void RunPaper(){
   if(header==null)return;groups.Clear();
   if(autoPaper==null||!autoPaper.Checked||storageFault){if(!storageFault)SaveAll();foreach(var name in ActiveBookNames())ViewBook(name,()=>{foreach(var t in tokens.Values){string reason=storageFault?"Armazenamento bloqueado":researchOnly.Checked&&autoScan.Checked?"Pesquisa: "+(MarketReject(t)??"Setup observado, sem ordem"):"Agente pausado";DecisionRow(t,reason);if(researchOnly.Checked&&autoScan.Checked&&!storageFault)CaptureDecision(t,name,reason);}});}
   else{
    foreach(var name in books.Keys.ToArray())Guard("Ciclo de "+name,()=>InBook(name,()=>{ManageExits();if(ActiveBookNames().Contains(name))RunEntries(name);else{PendingPaper stoppedWatch;if(watches.TryGetValue(name,out stoppedWatch)){RecordOrder(stoppedWatch,"Observacao cancelada: perfil desativado","Observacao cancelada");watches.Remove(name);}if(pending!=null)RecordOrder(pending,"Ordem cancelada: perfil desativado","Ordem perdida");pending=null;}RecordEquity();SaveBook();}));
   }
   RenderDecisionGroups();RenderFunnel();RenderAgent();SaveShadows();
  }
 }
}
