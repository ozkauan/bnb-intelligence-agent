using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 public partial class MainForm {
  static partial void VaultTests(Dictionary<string,Action> to,FakeNet net);static partial void LaneTests(Dictionary<string,Action> to,FakeNet net);static partial void FreshTests(Dictionary<string,Action> to,FakeNet net);static partial void CostTests(Dictionary<string,Action> to,FakeNet net);static partial void ReadyTests(Dictionary<string,Action> to,FakeNet net);
  static partial void JointP11(Dictionary<string,Action> to,FakeNet net); // written by the integration
  static Dictionary<string,Action> TestsP11(FakeNet net){
   var all=new Dictionary<string,Action>{{"p1.1 contrato motor",P11Engine},{"p1.1 contrato evidencias",P11Facts}};VaultTests(all,net);LaneTests(all,net);FreshTests(all,net);CostTests(all,net);ReadyTests(all,net);JointP11(all,net);foreach(var s in TestsP2(net))all[s.Key]=s.Value;return all;
  }
  static void P11Clean(){EngineLab.Use(null);ReadyFeed.Reset();P1Clean();}

  static void P11Engine(){
   string dir=NewFolder(),key,cohort,config;
   try{
    Check(EngineLab.All.Select(x=>x.Key).Distinct().Count()==EngineLab.All.Length&&EngineLab.All.All(x=>x.Key.IndexOfAny(new[]{'|',',',' '})<0&&x.Title.Length>5&&x.Note.Length>20),"opcoes descritas e com chave que cabe na configuracao");Check(Throws(()=>EngineLab.On("nada")),"opcao desconhecida e erro");
    using(var f=Open(dir)){
     Check(!EngineLab.Any&&EngineLab.Suffix==""&&f.engineBoxes.Count==EngineLab.All.Length&&f.engineBoxes.Values.All(b=>!b.Checked),"o motor experimental vem desligado");key=f.ReplayKey();Check(!key.Contains("motor="),"desligado, a chave e a de antes");
     config=RunContext.ConfigId(key,f.ChosenMode());cohort=Compatibility.CohortId(new RunContext{Engine="V",Config=config},Compatibility.Current);
     f.autoPaper.Checked=true;Check(f.SetEngine(EngineLab.ExitQueues,true)==null&&EngineLab.On(EngineLab.ExitQueues)&&!EngineLab.On(EngineLab.Scanner),"liga so uma");Check(!f.autoPaper.Checked,"ligar pausa as compras");
     string on=f.ReplayKey();Check(on==key+"|motor="+EngineLab.ExitQueues,"a opcao entra na chave: "+on);var c=CaseConfig.Parse(on);var was=CaseConfig.Parse(key);Check(c!=null&&was!=null&&c.Amount==was.Amount&&c.Dynamic==was.Dynamic&&c.Amount==5,"a chave continua legivel, com a entrada de US$ 5");
     string other=RunContext.ConfigId(on,f.ChosenMode());Check(other!=config&&Compatibility.CohortId(new RunContext{Engine="V",Config=other},Compatibility.Current)!=cohort,"ligada, a coorte e outra");
     Check(Compatibility.Judge(new RunContext{Build="1",Engine="V",Config=config},Compatibility.Current,new RunContext{Build="1",Engine="V",Config=other},Compatibility.Current).Change==Change.NewCohort,"e o tempo de uma nao passa para a outra");
     Check(Convert.ToString(SessionFacts.Flat(f.js.Serialize(f.Configuration()))["engine_options"])==EngineLab.ExitQueues,"o registro da configuracao diz o que esta ligado");f.closing=true;
    }
    EngineLab.Use(null);using(var f=Open(dir)){Check(EngineLab.On(EngineLab.ExitQueues)&&f.engineBoxes[EngineLab.ExitQueues].Checked,"a escolha continua depois de reabrir");Check(f.SetEngine(EngineLab.ExitQueues,false)==null&&f.ReplayKey()==key,"desligada de novo, volta a chave e a coorte de antes");f.SetEngine(EngineLab.Scanner,true);f.closing=true;}
    File.WriteAllText(Path.Combine(dir,"motor-experimental.json"),"{\"On\":[\"scanner_");
    using(var f=Open(dir)){Check(!EngineLab.Any&&f.recoveries.Any(x=>x.Contains("Opções experimentais"))&&!f.storageFault,"arquivo danificado desliga tudo, avisa e nao para o programa");Check(f.SetEngine(EngineLab.Scanner,true)==null&&Directory.GetFiles(dir,"motor-experimental.json.ilegivel-*").Length==1,"e o arquivo danificado e preservado");f.storageFault=true;Check(f.SetEngine(EngineLab.Scanner,false)!=null&&EngineLab.On(EngineLab.Scanner),"sem gravar, nada muda");f.closing=true;}
    File.WriteAllText(Path.Combine(dir,"motor-experimental.json"),"{\"On\":[\"opcao_do_futuro\"]}");using(var f=Open(dir)){Check(!EngineLab.Any&&f.ReplayKey()==key,"opcao que esta versao nao conhece fica desligada");f.closing=true;}
    int lines=0;LogTaps.Listen("teste","motor_experimental",v=>lines++);EngineLab.Differ(EngineLab.Scanner,"x",CA,"a","b");Check(lines==0,"desligada, nenhuma diferenca e registrada");EngineLab.Use(new[]{EngineLab.Scanner});EngineLab.Differ(EngineLab.Scanner,"x",CA,"a","b");Check(lines==1,"ligada, cada diferenca e registrada");
   }finally{P11Clean();}
  }
  static void P11Facts(){
   ReadyFeed.Reset();try{
    int heard=0,bad=0;ReadyFact last=null;ReadyFeed.Listen("bom",x=>{heard++;last=x;});ReadyFeed.Listen("ruim",x=>{bad++;throw new Exception("defeito");});
    foreach(var x in new Action[]{()=>ReadyFeed.Put("nada",1,1),()=>ReadyFeed.Put(ReadyFeed.ExitPrice,0,0,"x"),()=>ReadyFeed.Put(ReadyFeed.ExitPrice,2,1),()=>ReadyFeed.Put(ReadyFeed.ExitPrice,-1,1,"x"),()=>ReadyFeed.Put(ReadyFeed.ExitPrice,double.NaN,1,"x"),()=>ReadyFeed.Put(ReadyFeed.ExitPrice,0,double.PositiveInfinity,"x"),()=>ReadyFeed.Put(ReadyFeed.ExitPrice,0,1),()=>ReadyFeed.Put(ReadyFeed.ExitPrice,1,1,null,"rede-nova")})Check(Throws(x),"evidencia malformada recusada");
    Check(heard==0,"o que foi recusado nao chega a ninguem");ReadyFeed.Tell("nada",1,1);for(int i=0;i<5;i++)ReadyFeed.Tell(ReadyFeed.ExitPrice,3,5,"sem resposta da fonte",Chains.Bsc,"Momentum");
    Check(heard==5&&bad==Moments.MaxFaults&&last.Good==3&&last.Total==5&&last.Strategy=="Momentum"&&last.Chain==Chains.Bsc&&last.At.Kind==DateTimeKind.Utc,"quem falha sai, e quem ouve continua");
   }finally{P11Clean();}
  }

  // Testes.exe --decisoes-motor saida.txt [opcao,opcao]: the same comparison with the experimental options on. The rules and the money do not depend on them: only the key may differ.
  internal static int DecisionsWithEngine(string file,string keys){
   var want=keys==null?EngineLab.All.Select(x=>x.Key).ToArray():keys.Split(',');MainForm seen=null;Beside=(f,t)=>{if(seen!=f){seen=f;EngineLab.Use(want);}};
   try{int code=Decisions(file);Console.WriteLine("motor experimental: "+string.Join(",",want));return code;}finally{Beside=null;P11Clean();}
  }
 }
}
