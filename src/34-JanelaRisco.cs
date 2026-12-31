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
 public class DeskSettings{
  public string Mode;public decimal[] Values; public bool Dynamic,Audit,Exits,Scan;
 }
 public partial class MainForm{
  CheckBox exitSwitch;
  NumericUpDown exposure,ddLimit;bool deskReady;
  static bool Timely(Token t,int seconds){return t!=null&&t.Price>0&&!t.Frozen&&t.Seen<=DateTime.UtcNow&&DateTime.UtcNow-t.Seen<=TimeSpan.FromSeconds(seconds);}
  NumericUpDown[] Inputs(){return new[]{amount,gas,fee,slip,autoTP,autoSL,dailyLoss,lossStreak,trailGap,agentTop,agentDev,exposure,ddLimit};}
  string SettingsFile(){return Path.Combine(folder,"desk-7.json");}
  void RestoreDesk(){
   try{
    var fields=Inputs();
    var d=Recover(SettingsFile(),"Preferencias",text=>{var x=js.Deserialize<DeskSettings>(text);
     if(x==null||x.Values==null||x.Values.Length!=fields.Length||!strategyMode.Items.Contains(x.Mode)||fields.Where((f,i)=>x.Values[i]<f.Minimum||x.Values[i]>f.Maximum||decimal.Round(x.Values[i],f.DecimalPlaces)!=x.Values[i]).Any())throw new Exception("Parâmetros inválidos");return x;});
    if(d!=null){
     for(int i=0;i<fields.Length;i++)fields[i].Value=d.Values[i];
     strategyMode.SelectedItem=d.Mode;dynamicExit.Checked=d.Dynamic;researchOnly.Checked=d.Audit;autoScan.Checked=d.Scan;exitSwitch.Checked=d.Exits;
    }
    RestoreWalletView();autoPaper.Checked=false;deskReady=true;
    foreach(var input in fields)input.ValueChanged+=delegate{if(autoPaper.Checked)autoPaper.Checked=false;SaveDesk();};
    foreach(var box in new[]{autoScan,exitSwitch,researchOnly,dynamicExit})box.CheckedChanged+=delegate{SaveDesk();};
    strategyMode.SelectedIndexChanged+=delegate{SaveDesk();};
    if(books.Values.Any(b=>b.Positions.Count>0))Log("Posições recuperadas. Compras pausadas. Monitor de saídas "+(exitSwitch.Checked?"ligado":"desligado"));
   }catch(Exception e){storageFault=true;storageIssue="Configuração preservada, simulação bloqueada. "+e.Message;}
  }
  void SaveDesk(){if(!deskReady||storageFault)return;
   try{Atomic(SettingsFile(),js.Serialize(new DeskSettings{Mode=Convert.ToString(strategyMode.SelectedItem),Values=Inputs().Select(x=>x.Value).ToArray(),Dynamic=dynamicExit.Checked,Scan=autoScan.Checked,Audit=researchOnly.Checked,Exits=exitSwitch.Checked}));CaptureConfiguration();}
   catch(Exception e){storageIssue="Erro ao salvar preferências. "+e.Message;deskReady=false;autoPaper.Checked=false;Log(storageIssue);Notify(storageIssue,"triangle-alert",Theme.Red);}
  }
  double OpenLoss(){return book.Positions.Sum(p=>Math.Min(0,(MarkValue(p)??0)-p.Cost));}
  string RiskStop(){
   double value=book.Cash,cost=0;foreach(var p in book.Positions){var mark=RiskValue(p);if(!mark.HasValue)return "Risco desconhecido • posição sem cotação recente";value+=mark.Value;cost+=Math.Max(p.Cost,mark.Value);}
   string issue=BookIssue(book,InitialCash(BookName()));if(issue!=null)return "Divergência no livro virtual • "+issue;string hold=IntegrityHold(BookName());if(hold!=null)return "Integridade financeira • "+hold;if(DailyHalt())return "Limite diário ou sequência de perdas";
   if(cost+(double)amount.Value>(double)exposure.Value)return "Limite de exposição por carteira";
   double peak=Math.Max(book.HighWater,book.Cash+book.Positions.Sum(p=>p.Cost));
   if(peak>0&&(1-value/peak)*100>=(double)ddLimit.Value)return "Drawdown máximo";
   return null;
  }
  void ConfigureDesk(){Say("Cada limite vale por carteira simulada. A exposição usa o maior valor entre o custo restante e a saída estimada. Uma posição sem preço válido bloqueia entradas. A perda diária soma o realizado e as perdas abertas. O drawdown usa o pico de patrimônio registrado. Os limites bloqueiam entradas e não garantem preço de saída.\n\n"+StressText(),"Risco e cenários de estresse");}
  string StressText(){
   double a=(double)amount.Value,g=(double)gas.Value,f=(double)fee.Value,d=(double)slip.Value;
   var t=selected;
   if(t==null||!(t.Liquidity>0)||!t.EffectiveBuyTax.HasValue||!t.EffectiveSellTax.HasValue)return "Cenários ND. Escolha um token com liquidez e taxas verificadas.";
   var s=new StringBuilder("Choques hipotéticos em "+t.Symbol+" • entrada "+USD(a)+"\nResultado líquido se a saída ocorrer após o choque\n");
   foreach(var c in ResearchTests.Shocks(a,g,f,d,t))s.AppendLine(c);
   return s.ToString();
  }
 }
}
