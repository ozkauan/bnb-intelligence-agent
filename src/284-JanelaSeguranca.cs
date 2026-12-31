using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Where the audit of the networks meets the window. The cycle asks for the audits in its own threads; here nothing asks the internet.
 public partial class MainForm {
  internal SafetyDesk safety;Grid safeGrid,safeChecks;ComboBox safePick;Label safeNote;
  internal string SafeFolder(string chain){return Path.Combine(folder,"estudos-cadeia","redes-seguranca",chain);}
  partial void SafeStart(){safety=new SafetyDesk(SafeFolder);NetDesks.Safety=safety;}
  partial void SafeTick(DateTime now){if(safety==null)return;string wait=NetWaits();foreach(var c in StudiesP2.Networks)safety.Pause(c,wait);}
  partial void SafeClose(){if(safety==null)return;safety.Stop();if(ReferenceEquals(NetDesks.Safety,safety))NetDesks.Safety=null;}

  partial void SafePage(List<StudyPage> to){to.Add(new StudyPage{Title="Segurança",Content=BuildSafety(),Render=RenderSafety});}
  Control BuildSafety(){
   safeGrid=G("Ativo","Endereço","DEX","Situação","Imposto","Quando","Motivo").Widths(85,110,85,95,75,75,520).Right(4,5);safeGrid.Empty="Nenhum token auditado nesta rede desde que o programa abriu.";safeGrid.SelectionChanged+=delegate{RenderSafeChecks();};
   safeChecks=G("Verificação","Resultado","O que foi lido","Fonte").Widths(200,105,520,190);safeChecks.Empty="Escolha um token para ver cada verificação.";
   safePick=Choice(StudiesP2.Networks.Select(c=>(object)Chains.Find(c).Name).ToArray());safePick.SelectedIndex=0;safePick.SelectedIndexChanged+=delegate{RenderSafety();};safeNote=L("");
   return Stack(new Deck(true,8).Add(Frame(safeGrid),1,150).Add(Frame(safeChecks),1,150),Strip(new Picker(safePick,190,"Rede"),safeNote));
  }
  string SafeChain(){string name=Convert.ToString(safePick.SelectedItem);return StudiesP2.Networks.First(c=>Chains.Find(c).Name==name);}
  static string SafeState(SafetyState s){return s==SafetyState.Approved?"Aprovado":s==SafetyState.Refused?"Recusado":"Aguardando";}
  static string SafeTax(SafetyVerdict v){return v.BuyTaxPct.HasValue&&v.SellTaxPct.HasValue?Fmt.Pct(v.BuyTaxPct,1)+" / "+Fmt.Pct(v.SellTaxPct,1):Fmt.None;}
  void RenderSafety(){
   if(safeGrid==null||safety==null)return;string chain=SafeChain();var now=DateTime.UtcNow;var rows=safety.Recent(chain,100);
   safeGrid.Sync(rows.Select(x=>{var v=x.Verdict;string why=v.Reasons.Length==0?x.Held?"Nenhum alerta para a posição.":"Tudo o que é exigido foi lido e aprovado.":string.Join(". ",v.Reasons);return new GridRow((x.Held?"p|":"c|")+x.Key.Address+"|"+x.Key.Pair,string.IsNullOrWhiteSpace(x.Symbol)?Fmt.None:x.Symbol,Fmt.Short(x.Key.Address),x.Key.Dex,SafeState(v.State)+(x.Held?" (posição)":""),SafeTax(v),NetSeconds(Math.Max(0,(now-x.At).TotalSeconds)),why)
     .Tint(3,v.State==SafetyState.Approved?Theme.Cyan:v.State==SafetyState.Refused?Theme.Red:Theme.Amber).Tip(1,x.Key.Address).Tip(4,"Imposto de compra e de venda.").Tip(6,why);}).ToList());
   var t=safety.Totals(chain);safeNote.Text="Desde a abertura: "+t.Approved+" aprovados, "+t.Refused+" recusados, "+t.Waiting+" aguardando dado. Aprovado quer dizer que nada do que é verificado reprovou. Não garante que o token seja seguro."+(safety.Fault==null?"":" Aviso: "+safety.Fault+".");RenderSafeChecks();
  }
  void RenderSafeChecks(){
   if(safeChecks==null||safety==null)return;string id=safeGrid.SelectedRows.Count>0?safeGrid.SelectedRows[0].Tag as string:null;var x=id==null?null:safety.Recent(SafeChain(),SafetyDesk.Keep).FirstOrDefault(r=>(r.Held?"p|":"c|")+r.Key.Address+"|"+r.Key.Pair==id);
   safeChecks.Sync(x==null?new List<GridRow>():x.Verdict.Checks.Select(c=>new GridRow(c.Key,c.Title,c.State==SafetyMark.Passed?"Passou":c.State==SafetyMark.Failed?"Reprovou":"Sem prova",c.Text??c.Why,c.Source??Fmt.None).Tint(1,c.State==SafetyMark.Passed?Theme.Cyan:c.State==SafetyMark.Failed?Theme.Red:Theme.Amber).Tip(2,c.Text??c.Why)).ToList());
  }

  // ---- Report and files
  partial void SafeReport(List<StudyReport> to){if(safety!=null&&StudiesP2.Networks.Any(c=>{var t=safety.Totals(c);return Studies.On(StudiesP2.Operate(c))||t.LastAt!=DateTime.MinValue;}))to.Add(new StudyReport{Front="P2-C",Title="Segurança das redes",Text=SafeText(safety)});}
  static string SafeTop(Dictionary<string,int> d){return string.Join("; ",d.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+" "+x.Value));}
  internal static string SafeText(SafetyDesk desk){
   var b=new StringBuilder("Segurança das redes. Dado que não foi lido fica como desconhecido e impede a compra. Aprovado não é garantia de que o token seja seguro.\r\n");
   foreach(var c in StudiesP2.Networks){var t=desk.Totals(c);b.Append("\r\n"+Chains.Find(c).Name+" ("+desk.RulesOf(c)+"): "+t.Approved+" aprovações, "+t.Refused+" recusas e "+t.Waiting+" auditorias sem dado suficiente desde a abertura. O mesmo token pode aparecer mais de uma vez.\r\n");
    if(t.Refusals.Count>0)b.Append("  Motivos das recusas: "+SafeTop(t.Refusals)+".\r\n");if(t.Doubts.Count>0)b.Append("  O que faltou provar: "+SafeTop(t.Doubts)+".\r\n");if(t.Errors>0)b.Append("  Falhas internas: "+t.Errors+", a última "+t.LastError+".\r\n");}
   if(desk.Fault!=null)b.Append("\r\nAviso: "+desk.Fault+".\r\n");return b.ToString();
  }
  // The audits of the two newest days, as they were written. They only have public data of the markets.
  partial void SafeExport(string stage){
   if(safety==null)return;string root=Path.Combine(stage,"redes-seguranca");foreach(var c in StudiesP2.Networks){
    var from=new DirectoryInfo(SafeFolder(c));if(!from.Exists)continue;string to=Path.Combine(root,c);Directory.CreateDirectory(to);
    foreach(var f in from.GetFiles("laudos-*.csv").OrderByDescending(f=>f.Name,StringComparer.Ordinal).Take(2))using(var r=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var o=File.Create(Path.Combine(to,f.Name)))r.CopyTo(o);}
   if(Directory.Exists(root))File.WriteAllText(Path.Combine(root,"resumo.txt"),SafeText(safety),new UTF8Encoding(true));
  }
 }
}
