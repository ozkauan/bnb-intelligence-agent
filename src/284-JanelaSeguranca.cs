using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Where the audit of the networks meets the window. The cycle asks for the audits in its own threads; here nothing asks the internet.
 public partial class MainForm {
  internal SafetyDesk safety;internal SafetyProbe safeProbe;Grid safeGrid,safeChecks;ComboBox safePick;Label safeNote;
  internal string SafeFolder(string chain){return Path.Combine(folder,"estudos-cadeia","redes-seguranca",chain);}
  partial void SafeStart(){safety=new SafetyDesk(SafeFolder);safeProbe=new SafetyProbe();var probe=safeProbe;safety.Made=(k,v,left,held)=>probe.Offer(k,v,left,held);NetDesks.Safety=safety;}
  partial void SafeTick(DateTime now){if(safety==null)return;string wait=NetWaits();foreach(var c in StudiesP2.Networks){safety.Pause(c,wait);safeProbe.Pause(c,wait??(Studies.On(StudiesP2.Operate(c))?null:"rede desligada"));}safeProbe.Tick(now);}
  partial void SafeClose(){if(safety==null)return;safeProbe.Stop();safety.Stop();if(ReferenceEquals(NetDesks.Safety,safety))NetDesks.Safety=null;}

  partial void SafePage(List<StudyPage> to){to.Add(new StudyPage{Title="Segurança",Content=BuildSafety(),Render=RenderSafety});}
  Control BuildSafety(){
   safeGrid=G("Ativo","Endereço","DEX","Situação","Imposto","Quando","Motivo").Widths(85,110,85,95,75,75,520).Right(4,5);safeGrid.Empty="Nenhum token auditado nesta rede desde que o programa abriu.";safeGrid.SelectionChanged+=delegate{RenderSafeChecks();};
   safeChecks=G("Verificação","Resultado","Evidência","O que foi lido","Fonte").Widths(200,105,115,470,160);safeChecks.Empty="Escolha um token para ver cada verificação.";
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
  static string SafeKind(string n){return n.Substring(0,1).ToUpperInvariant()+n.Substring(1);}
  // The indicators under study come after the checks, and never have a result.
  IEnumerable<GridRow> SafeStudied(AssetKey key){
   var mine=new HashSet<string>(SafetyProbe.Keys(key.Chain));return ReadingBoard.At(key,DateTime.UtcNow).Where(i=>mine.Contains(i.Key)).Select(i=>new GridRow("x|"+i.Key,Title(i.Key),"Não decide","Experimental",i.Has?i.Text??(i.Key.EndsWith("_pct",StringComparison.Ordinal)?Fmt.Pct(i.Value,1):Fmt.Count(i.Value)):i.Why,(i.Source??Fmt.None)+", "+i.StateName).Tint(1,Theme.Text3).Tint(2,Theme.Text3).Tip(2,SafetyNature.Tip(SafetyNature.Experimental)).Tip(3,i.Limits??i.Why));
  }
  void RenderSafeChecks(){
   if(safeChecks==null||safety==null)return;string id=safeGrid.SelectedRows.Count>0?safeGrid.SelectedRows[0].Tag as string:null;var x=id==null?null:safety.Recent(SafeChain(),SafetyDesk.Keep).FirstOrDefault(r=>(r.Held?"p|":"c|")+r.Key.Address+"|"+r.Key.Pair==id);
   safeChecks.Sync(x==null?new List<GridRow>():x.Verdict.Checks.Select(c=>new GridRow(c.Key,c.Title,c.State==SafetyMark.Passed?"Passou":c.State==SafetyMark.Failed?"Reprovou":"Sem prova",SafeKind(SafetyNature.Of(c)),c.Text??c.Why,c.Source??Fmt.None).Tint(1,c.State==SafetyMark.Passed?Theme.Cyan:c.State==SafetyMark.Failed?Theme.Red:Theme.Amber).Tip(2,SafetyNature.Tip(SafetyNature.Of(c))).Tip(3,c.Text??c.Why)).Concat(SafeStudied(x.Key)).ToList());
  }

  // ---- Report and files
  partial void SafeReport(List<StudyReport> to){if(safety!=null&&StudiesP2.Networks.Any(c=>{var t=safety.Totals(c);return Studies.On(StudiesP2.Operate(c))||t.LastAt!=DateTime.MinValue;}))to.Add(new StudyReport{Front="P2-C",Title="Segurança das redes",Text=SafeText(safety,safeProbe)});}
  static string SafeTop(Dictionary<string,int> d){return string.Join("; ",d.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+" "+x.Value));}
  internal static string SafeText(SafetyDesk desk,SafetyProbe probe=null){
   var b=new StringBuilder("Segurança das redes. Dado que não foi lido fica como desconhecido e impede a compra. Aprovado não é garantia de que o token seja seguro.\r\n");
   foreach(var c in StudiesP2.Networks){var t=desk.Totals(c);b.Append("\r\n"+Chains.Find(c).Name+" ("+desk.RulesOf(c)+"): "+t.Approved+" aprovações, "+t.Refused+" recusas e "+t.Waiting+" auditorias sem dado suficiente desde a abertura. O mesmo token pode aparecer mais de uma vez.\r\n");
    if(t.Refusals.Count>0)b.Append("  Motivos das recusas: "+SafeTop(t.Refusals)+".\r\n");if(t.Doubts.Count>0)b.Append("  O que faltou provar: "+SafeTop(t.Doubts)+".\r\n");var steps=desk.Funnel(c);if(steps.Length>0){b.Append("  Ativos diferentes em cada verificação (chegaram, passaram, reprovaram, sem prova):\r\n");foreach(var s in steps)b.Append("   "+s.Title+": "+s.Reached+", "+s.Passed+", "+s.Failed+", "+s.Unknown+"\r\n");}
    if(probe!=null){var p=probe.Of(c);b.Append("  Indicadores experimentais, que não decidem: "+p.Done+" ativos completos, "+p.Partial+" em parte, "+p.Queue+" na fila."+(p.Rests>0?" A fonte limitou "+p.Rests+" vezes, e cada pausa dura "+SafetyProbe.RestMinutes+" min.":"")+(p.Why==null?"":" Último motivo: "+p.Why+".")+"\r\n");}if(t.Errors>0)b.Append("  Falhas internas: "+t.Errors+", a última "+t.LastError+".\r\n");}
   if(desk.Fault!=null)b.Append("\r\nAviso: "+desk.Fault+".\r\n");return b.ToString();
  }
  // The count of each filter with all the audits that are still kept, and not only the ones of this session.
  internal static string SafeSteps(Func<string,string> folder){
   var b=new StringBuilder("rede,regras,ordem,verificacao,ativos_que_chegaram,passaram,reprovaram,sem_prova,ativos_auditados,linhas_ilegiveis\r\n");
   foreach(var c in StudiesP2.Networks){var dir=new DirectoryInfo(folder(c));if(!dir.Exists)continue;int bad;var f=SafetyFunnel.Read(dir.GetFiles("laudos-*.csv").OrderBy(x=>x.Name,StringComparer.Ordinal).SelectMany(x=>SafeLines(x.FullName)),out bad);int n=0;string last=null;
    foreach(var s in f.Steps()){if(s.Rules!=last){n=0;last=s.Rules;}b.Append(string.Join(",",new object[]{c,s.Rules,++n,s.Key,s.Reached,s.Passed,s.Failed,s.Unknown,f.Count,bad})+"\r\n");}}return b.ToString();
  }
  static IEnumerable<string> SafeLines(string path){using(var r=new StreamReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete),Encoding.UTF8)){string l;while((l=r.ReadLine())!=null)yield return l;}}
  // The audits of the two newest days, as they were written. They only have public data of the markets.
  partial void SafeExport(string stage){
   if(safety==null)return;string root=Path.Combine(stage,"redes-seguranca");foreach(var c in StudiesP2.Networks){
    var from=new DirectoryInfo(SafeFolder(c));if(!from.Exists)continue;string to=Path.Combine(root,c);Directory.CreateDirectory(to);
    foreach(var f in from.GetFiles("laudos-*.csv").OrderByDescending(f=>f.Name,StringComparer.Ordinal).Take(2))using(var r=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var o=File.Create(Path.Combine(to,f.Name)))r.CopyTo(o);}
   if(!Directory.Exists(root))return;File.WriteAllText(Path.Combine(root,"resumo.txt"),SafeText(safety,safeProbe),new UTF8Encoding(true));File.WriteAllText(Path.Combine(root,"filtros.csv"),SafeSteps(SafeFolder),new UTF8Encoding(true));
  }
 }
}
