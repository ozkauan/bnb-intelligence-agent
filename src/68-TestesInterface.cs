using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // Runs inside the updater's self-test, so it is short and never needs a visible window or the network.
  public static void TestLayout(){
   Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("Interface: "+name);};
   using(var w=new MainForm(true)){
    w.storageFault=true;w.PerformLayout();
    check(w.ChosenMode()==PortfolioRules.Shared&&w.exitSwitch.Checked&&w.autoScan.Checked&&!w.autoPaper.Checked,"estado inicial do agente");
    var entry=w.pages["Agente"].Controls.Find("EntradaUSD",true).OfType<NumberField>().ToArray();check(entry.Length==2&&entry.All(x=>x.Value==w.amount.Value&&x.Value==5),"valor da entrada no agente");
    check(HeaderBar.Pages.All(w.pages.ContainsKey)&&w.pages.Count==HeaderBar.Pages.Length&&w.Showing("Pulse"),"todas as telas existem");
    foreach(var name in HeaderBar.Pages){w.Go(name);check(w.pages.Count(p=>p.Value==w.pages[name])==1&&w.page==name,"abrir "+name);var s=w.pages[name] as Sections;if(s!=null)for(int i=0;i<s.Count;i++)s.Index=i;}
    // A filter or preset of the lists must never reach the engine.
    string key=w.ReplayKey();w.Prefs.Columns[0].Filter.Min["liquidez"]=1e9;w.pulseColumns[0].UsePreset(w.Prefs.Presets.Last());w.TableMode(true);w.TableMode(false);w.minL.Value=5000;check(w.ReplayKey()==key&&!w.autoPaper.Checked,"filtro visual separado do motor");
    string ca="0x"+new string('a',40);var t=new Token{Address=ca,Pair="0x"+new string('b',40),Dex="pancakeswap",Symbol="TESTE",Name="Exemplo",Price=1,Seen=DateTime.UtcNow};w.tokens[ca]=t;w.groups.Clear();w.BuildViews();var v=w.views.Values.Single();
    check(v.State!=AgentState.Eligible,"sem dados nunca vira elegivel");var r=w.Report(t);check(r.Decision.Count>12&&r.Decision.Any(l=>l.Ok==null)&&r.Security.All(l=>l.Ok!=true),"dado ausente nao aparece como aprovado");
    check(Fmt.Usd(null)==Fmt.None&&Fmt.Pct(null)==Fmt.None&&TokenMetrics.All.Where(m=>m.Key!="cobertura").All(m=>m.Read(t).Text==Fmt.None),"desconhecido nunca vira zero");
    w.Choose(t);w.Emergency();check(w.Status().Label=="Emergência"&&!w.autoScan.Checked&&!w.exitSwitch.Checked,"parada de emergencia");
   }
  }
 }
}
