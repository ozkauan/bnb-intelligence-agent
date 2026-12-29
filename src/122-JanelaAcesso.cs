using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // Where the experimental access, the quality of the quotes and the coverage of the refusals meet the window. The engine reads nothing of this file.
 public sealed class AccessUse {public string Day;public int Questions;}
 public partial class MainForm {
  internal SpareAccess chainAccess;DateTime accessWritten,accessBegan;int accessFailures;readonly List<string> accessNotes=new List<string>();
  const string UseHeader="fonte,estudo,pedidos,perguntas,respondidos,limitados,bloco_ausente,invalidos,falhas,nao_oferecidos,da_memoria,compartilhados,recusados_sem_consulta,repetidos,bytes,media_ms,maior_ms";
  string AccessUsePath(){return Path.Combine(StudyFolder("acesso"),"uso.json");}
  partial void AccessStart(){
   accessBegan=accessWritten=DateTime.UtcNow;chainAccess=new SpareAccess(()=>Studies.On(Studies.Access)){Stopped="o programa está abrindo"};
   try{var path=AccessUsePath();if(File.Exists(path)){var u=js.Deserialize<AccessUse>(File.ReadAllText(path));DateTime day;if(u!=null&&u.Questions>=0&&DateTime.TryParseExact(u.Day,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AdjustToUniversal|System.Globalization.DateTimeStyles.AssumeUniversal,out day)&&day<=DateTime.UtcNow){chainAccess.Day=day;chainAccess.Today=u.Questions;}}}catch(Exception e){AccessNote("uso do dia não pôde ser lido: "+e.GetType().Name);}
   SpareChain.Now=chainAccess;QualityStart();FunnelStart();
  }
  void AccessNote(string text){if(accessNotes.Count<20)accessNotes.Add(text);Log("Acesso experimental: "+text);}
  // What the agent needs comes first. An unknown state of the agent also means "wait".
  internal string AccessStopped(){return closing?"o programa está fechando":storageFault?"o armazenamento falhou":null;}
  internal string AccessYields(){bool held=books.Values.Any(b=>b.Positions.Count>0);return confirming?"o agente está confirmando um pool na cadeia":held&&monitorFailures>0?"o monitor de posições falhou na última leitura":held&&PublicApi.Pressed(DateTime.UtcNow)?"a fonte das posições está limitada":null;}
  partial void AccessTick(DateTime now){
   if(chainAccess==null)return;chainAccess.Stopped=AccessStopped();chainAccess.Yield=AccessYields();QualityTick(now);FunnelTick(now);if(now-accessWritten>=TimeSpan.FromMinutes(5)||now<accessWritten)AccessWrite(now);
  }
  void AccessWrite(DateTime now){
   accessWritten=now;var all=chainAccess.TakeMeters();if(all.Length==0)return;foreach(var m in all)DiagnosticsLog.Write("cadeia_consumo",UseHeader,m.Node==""?"memoria":m.Node,m.Study,m.Requests,m.Calls,m.Good,m.Limited,m.NotYet,m.Bad,m.Transient,m.Unsupported,m.Cached,m.Shared,m.Refused,m.Repeated,m.Bytes,m.Requests==0?(double?)null:Math.Round(m.Ms/m.Requests,1),Math.Round(m.Longest,1));
   foreach(var n in chainAccess.Nodes)if(n.Top>0||n.Wrong!=null)DiagnosticsLog.Write("cadeia_fontes","fonte,bloco_mais_novo,atraso_blocos,idade_do_bloco_s,ritmo_por_minuto,limites_recebidos,perguntas_hoje,rede",n.Host,n.Top,chainAccess.Lag(n),n.HeadAge,n.Budget.Rate,n.Budget.Limits,chainAccess.Today,n.Wrong??(n.Top>0?SpareAccess.ChainId:null));
   try{Atomic(AccessUsePath(),js.Serialize(new AccessUse{Day=chainAccess.Day==DateTime.MinValue?DateTime.UtcNow.ToString("yyyy-MM-dd"):chainAccess.Day.ToString("yyyy-MM-dd"),Questions=chainAccess.Today}));}catch(Exception e){if(accessFailures++==0)AccessNote("uso do dia não pôde ser gravado: "+e.GetType().Name);}
  }
  partial void AccessClose(){if(chainAccess==null)return;chainAccess.Stopped="o programa está fechando";CloseStudy("Uso do acesso",()=>AccessWrite(DateTime.UtcNow));CloseStudy("Qualidade das cotações",QualityClose);CloseStudy("Cobertura das rejeições",FunnelClose);if(SpareChain.Now==chainAccess)SpareChain.Now=SpareChain.None;}
  partial void AccessExport(string stage){QualityExport(stage);FunnelExport(stage);}
  partial void AccessReport(List<StudyReport> to){
   var b=new StringBuilder();if(chainAccess==null)return;b.Append("Acesso experimental: "+(chainAccess.Refusal("relatorio")??"ligado")+". Perguntas hoje: "+chainAccess.Today+" de "+SpareAccess.PerDay+". Itens guardados na memória: "+chainAccess.Items+".\r\n");
   foreach(var n in chainAccess.Nodes)b.Append("  "+n.Host+": ritmo "+n.Budget.Rate.ToString("0")+" por minuto, no máximo "+n.Budget.Max+(n.Budget.Limits>0?", "+n.Budget.Limits+" limites recebidos":"")+(n.Wrong!=null?", fora de uso porque responde por outra rede ("+n.Wrong+")":n.Top>0?", último bloco "+n.Top+", atraso de "+chainAccess.Lag(n)+" blocos":", ainda sem resposta")+".\r\n");
   foreach(var x in accessNotes)b.Append("  "+x+"\r\n");to.Add(new StudyReport{Front="C",Title="Acesso à cadeia",Text=b.ToString()});QualityReport(to);FunnelReport(to);
  }
 }
}
