using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,Action> Contracts526(){return new Dictionary<string,Action>{{"contratos partes",ContractParts},{"contratos compatibilidade",ContractRules},{"contratos eventos",ContractEvents}};}
  internal static Dictionary<string,string> PartsOf(string src){
   var files=Directory.GetFiles(src,"*.cs").ToDictionary(f=>Path.GetFileName(f),f=>File.ReadAllText(f));var lost=files.Keys.Where(f=>Compatibility.PartOf(f)==null).ToArray();
   if(lost.Length>0)throw new Exception("Arquivos sem parte em src/40-Compatibilidade.cs: "+string.Join(", ",lost));
   return new[]{Compatibility.Decision,Compatibility.Counting,Compatibility.Study}.ToDictionary(p=>p,p=>Compatibility.HashOf(files.Where(f=>Compatibility.PartOf(f.Key)==p)));
  }
  // --contrato [folder of the sources]: the parts to write in src/40-Compatibilidade.cs.
  internal static int ContractTool(string src){foreach(var p in PartsOf(src))Console.WriteLine(p.Key+" "+p.Value);return 0;}
  static void ContractParts(){
   if(!Directory.Exists("src"))throw new Exception("FALHOU: rode na raiz do repositorio, sem src");var now=PartsOf("src");
   foreach(var p in now)Check(Compatibility.Current[p.Key]==p.Value,"a parte \""+p.Key+"\" mudou para "+p.Value+". Atualize Current em src/40-Compatibilidade.cs. Se a mudanca nao altera o resultado, acrescente uma linha em Proofs com a prova");
   // What was published does not change. A new hash goes only in Current and Proofs.
   var b524=Compatibility.Known("524");var b525=Compatibility.Known("525");Check(b524[Compatibility.Decision]=="0e3f0802ac22810f"&&b525[Compatibility.Decision]=="cc1dafadfd4059be"&&new[]{b524,b525}.All(b=>b[Compatibility.Counting]=="b8e38dd6bcd3e7d0"&&b[Compatibility.Study]=="eb5deab5f3e41f35"),"os codigos publicados da 524 e da 525 sao historicos");
   var b526=Compatibility.Known("526");Check(b526[Compatibility.Decision]=="e40193a7311eaaef"&&b526[Compatibility.Counting]=="18823eeb06489e39"&&b526[Compatibility.Study]=="012cf2bfe8837a00","o codigo publicado da 526 e historico");
   Func<string,RunContext> of=b=>new RunContext{Build=b,Engine="V",Config="c"};var from525=Compatibility.Judge(of("525"),b525,of("nova"),Compatibility.Current);Check(from525.KeepsCohort&&from525.KeepsTime&&from525.Why.Contains("equivalência provada")&&Compatibility.Judge(of("525"),b525,of("nova"),Compatibility.Current,new Compatibility.Proof[0]).Change==Change.NewCohort,"da 525 para ca, so a prova mantem a coorte");
   var from526=Compatibility.Judge(of("526"),b526,of("nova"),Compatibility.Current);Check(from526.KeepsCohort&&from526.KeepsTime,"da 526 para ca, a coorte e as 72 horas continuam: "+from526.Why);
   Check(Compatibility.Judge(of("524"),b524,of("nova"),Compatibility.Current).Change==Change.NewCohort,"da 524 para ca, nova coorte");
   var b530=Compatibility.Known("530");Check(b530[Compatibility.Decision]=="09f173ac4c653056"&&b530[Compatibility.Study]=="0aedd826372b6ee2"&&Compatibility.Proofs.Any(p=>p.From=="cc1dafadfd4059be"&&p.To==b530[Compatibility.Decision]),"provas anteriores continuam ligadas ao hash publicado da 530");
   var from530=Compatibility.Judge(of("530"),b530,of("nova"),Compatibility.Current);Check(from530.KeepsCohort&&from530.KeepsTime&&from530.Different.Contains(Compatibility.Study),"da 530, decisao provada; estudos novos nao se comparam aos antigos");
   foreach(var p in Compatibility.Proofs)Check(p.Evidence.Length>30&&p.From!=p.To,"prova descrita");
   var one=new Dictionary<string,string>{{"a.cs","x\r\nBuildNumber=\"525\";\r\n"}};var two=new Dictionary<string,string>{{"a.cs","\uFEFFx\nBuildNumber=\"600\";"}};var three=new Dictionary<string,string>{{"a.cs","x\nBuildNumber=\"600\"; "}};var four=new Dictionary<string,string>{{"a.cs","y\nBuildNumber=\"600\";"}};
   Check(Compatibility.HashOf(one)==Compatibility.HashOf(two)&&Compatibility.HashOf(one)==Compatibility.HashOf(three)&&Compatibility.HashOf(one)!=Compatibility.HashOf(four),"numero da build e fim de linha nao contam, codigo conta");
  }
  static void ContractRules(){
   Func<string,string,string,string,RunContext> run=(build,engine,config,cohort)=>new RunContext{Build=build,Engine=engine,Config=config,Cohort=cohort};Func<string,string,string,Dictionary<string,string>> parts=(d,c,s)=>new Dictionary<string,string>{{Compatibility.Decision,d},{Compatibility.Counting,c},{Compatibility.Study,s}};
   var none=new Compatibility.Proof[0];Func<RunContext,Dictionary<string,string>,RunContext,Dictionary<string,string>,Compatibility.Verdict> judge=(a,pa,b,pb)=>Compatibility.Judge(a,pa,b,pb,none);var old=run("1","V1","c","x");
   Check(judge(old,parts("d","c","s"),run("1","V1","c",""),parts("d","c","s")).Change==Change.Same,"mesma build");var v=judge(old,parts("d","c","s"),run("2","V1","c",""),parts("d","c","s"));Check(v.Change==Change.Compatible&&v.KeepsTime&&v.KeepsCohort,"so a interface mudou");
   v=judge(old,parts("d","c","s"),run("2","V1","c",""),parts("d","c","s2"));Check(v.Change==Change.Compatible&&v.Different.Single()==Compatibility.Study&&v.Why.Contains("estudos sombra mudaram"),"so os estudos mudaram");
   v=judge(old,parts("d","c","s"),run("2","V1","c",""),parts("d","c2","s"));Check(v.Change==Change.Recount&&v.KeepsCohort&&!v.KeepsTime,"so a contagem mudou");
   Check(judge(old,parts("d","c","s"),run("2","V1","c",""),parts("d2","c","s")).Change==Change.NewCohort,"codigo de decisao mudou, com o mesmo motor");Check(judge(old,parts("d","c","s"),run("1","V1","c",""),parts("d2","c","s")).Change==Change.NewCohort,"mesmo numero de build nao prova nada");
   Check(judge(old,parts("d","c","s"),run("2","V2","c",""),parts("d","c","s")).Change==Change.NewCohort,"motor novo");Check(judge(old,parts("d","c","s"),run("1","V1","c9",""),parts("d","c","s")).Change==Change.NewCohort,"parametros novos");
   foreach(var x in new[]{judge(null,null,old,parts("d","c","s")),judge(old,null,run("2","V1","c",""),parts("d","c","s")),judge(run("1","V1","",""),parts("d","c","s"),old,parts("d","c","s"))})Check(x.Change==Change.Unknown&&!x.KeepsCohort&&x.Why.Length>20,"na duvida, nova coorte com justificativa");
   var proof=new[]{new Compatibility.Proof{Part=Compatibility.Decision,From="d",To="d2",Evidence="decisoes iguais em cem mil cenarios"}};v=Compatibility.Judge(old,parts("d","c","s"),run("2","V1","c",""),parts("d2","c","s"),proof);Check(v.Change==Change.Compatible&&v.Why.Contains("cem mil"),"equivalencia provada");
   Check(Compatibility.Judge(old,parts("d","c","s"),run("2","V1","c",""),parts("d3","c","s"),proof).Change==Change.NewCohort&&Compatibility.Judge(old,parts("d2","c","s"),run("2","V1","c",""),parts("d","c","s"),proof).Change==Change.NewCohort,"a prova vale so para os dois codigos dela, nesta ordem");
   Check(Compatibility.CohortId(old,parts("d","c","s"))==Compatibility.CohortId(run("9","V1","c","z"),parts("d","c9","s9"))&&Compatibility.CohortId(old,parts("d","c","s"))!=Compatibility.CohortId(old,parts("e","c","s")),"mesmas condicoes, mesma coorte");
  }
  static void ContractEvents(){
   var js=new System.Web.Script.Serialization.JavaScriptSerializer();var at=new DateTime(2026,1,5,10,17,30,DateTimeKind.Utc).AddTicks(1234567);Check(History.Time(History.Text(at))==at&&History.Text(DateTime.MinValue)==""&&History.Time("lixo")==DateTime.MinValue,"hora vai e volta sem perda");
   var e=new HistoryEvent{Id="1",Type=History.Operation,At=History.Text(at),Run=new RunContext{Build="7",Engine="V1",Session="s",Config="c",Cohort="k"}};e.Data["carteira"]="A";e.Data["lado"]="Venda virtual";e.Data["valor"]=5.25;e.Data["pnl"]=null;e.Data["pnl_posicao"]=-1.5;e.Data["setup"]="Momentum";
   var back=js.Deserialize<HistoryEvent>(js.Serialize(e));var o=OperationFact.Of(back);Check(!o.Buy&&o.Final&&o.Amount==5.25&&!o.Pnl.HasValue&&o.PositionPnl==-1.5&&!o.Costs.HasValue&&o.At==at&&o.Run.Cohort=="k","operacao lida, com o que falta vazio");
   Func<HistoryFilter,bool> has=f=>f.Has(back);Check(has(new HistoryFilter())&&has(new HistoryFilter{Build="7",Engine="V1",Cohort="k",Session="s",Config="c",Wallet="A",Strategy="Momentum",Types=new[]{History.Operation},From=at,To=at.AddTicks(1)}),"filtro aceita");
   Check(!has(new HistoryFilter{Build="8"})&&!has(new HistoryFilter{Wallet="B"})&&!has(new HistoryFilter{To=at})&&!has(new HistoryFilter{Types=new[]{History.Hour}}),"filtro recusa");Check(!new HistoryFilter{Wallet="A"}.Has(new HistoryEvent{Type=History.Hour,At=back.At}),"evento sem carteira fica fora do filtro de carteira");
   Check(OperationFact.Of(new HistoryEvent{Type=History.Hour})==null,"so operacoes viram operacao");
  }
 }
}
