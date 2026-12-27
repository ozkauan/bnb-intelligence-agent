// Teste conjunto das builds 523 e 524 (ponto 6 da revisao): o produtor real da 523 grava os registros e o leitor real da 524 os consome.
// Publicacoes, contas, tokens e relogio sao simulados. O J7 Tracker real nunca e contatado.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,Action> Joint523524(FakeNet net){return new Dictionary<string,Action>{{"523+524 narrativas no laboratorio",()=>JointStory(net)}};}
  // The times are the ones of Radar523 in tests/Social523.cs, in minutes after S0.
  static void JointStory(FakeNet net){
   string dir=NewFolder(),a=Addr('a'),b=Addr('b'),c=Addr('c');Radar523(net,dir);var log=StoryLog.Load(Path.Combine(dir,"registros"));Func<string,double,Story> at=(ca,m)=>log.At(ca,S0.AddMinutes(m));
   Action<string,double,Story,string> check=(ca,m,want,what)=>{var got=at(ca,m);Check(got==want,what+" (minuto "+m+"): "+got+", esperado "+want);};
   foreach(double m in new[]{1,30,59.5})check(a,m,Story.Unknown,"fonte recente, sem uma hora completa");
   // The last line of token a is before minute 70. It must hold while the source delivers, hours later, and at any second between two evaluations.
   foreach(double m in new[]{70,100,130,160,190,220,239.9})check(a,m,Story.Organic,"vinculo sem mudancas ha horas");
   check(b,120,Story.None,"token b ainda sem narrativa, com a fonte entregando");check(a,120,Story.Organic,"token a no mesmo momento");check(b,180,Story.Organic,"token b muda na sua hora");check(a,180,Story.Organic,"mudanca de b nao altera a");check(c,180,Story.None,"token c nunca teve narrativa");
   // b appeared in the posts at minute 154 and is a sample only some minutes later. Nothing written later is used before its time.
   var first=Rows523(dir,"social_tokens").Where(r=>r[3]==b&&r[7]=="Orgânica provável").Select(r=>Minute523(r[0])).Min();Check(at(b,first-.01)!=Story.Organic&&at(b,first+.01)==Story.Organic,"resultado so depois de gravado: "+first);
   // The evaluation of minute 200 ends 40 s later.
   var slow=Rows523(dir,"social_coverage").Single(r=>r[2]!=""&&Math.Abs(Minute523(r[2])-200)<.001);Check(Math.Abs(Minute523(slow[0])-200-40/60.0)<.001,"atraso entre avaliacao e gravacao");check(a,200.3,Story.Organic,"durante a avaliacao lenta vale a anterior");
   foreach(double m in new[]{241.1,245,255,300,309})check(a,m,Story.Unknown,"fonte fora ou ha menos de uma hora de volta");foreach(double m in new[]{241.1,300})check(c,m,Story.Unknown,"sem cobertura nao se afirma ausencia");check(a,320,Story.Organic,"cobertura recuperada");check(c,320,Story.None,"ausencia volta a ser afirmada");
   foreach(double m in new[]{330.1,335,345,399})check(a,m,Story.Unknown,"programa fechado, e depois sessao nova sem uma hora completa");check(a,410,Story.Organic,"segunda sessao coberta");
   // The gap is part of a change: a line with lacuna is followed by one without it when the same subject is back.
   var back=Rows523(dir,"social_tokens").Where(r=>r[3]==a&&Minute523(r[0])>240.5&&Minute523(r[0])<330).ToArray();Check(back.Any(r=>r[13]=="True")&&back.Last()[13]=="False"&&back.Select(r=>r[5]).Distinct().Count()==1,"mesma narrativa depois da queda, sem lacuna");
   // Killed at 420, last evaluation at 419: nothing says that it ended.
   foreach(double m in new[]{421,425,480,1000})check(a,m,Story.Unknown,"programa morto nao prolonga a classificacao");check("0x"+new string('9',40),180,Story.Unknown,"token nunca avaliado");
   // Without the record of coverage nothing is known.
   foreach(var f in Directory.GetFiles(dir,"social_coverage*",SearchOption.AllDirectories))File.Delete(f);log=StoryLog.Load(Path.Combine(dir,"registros"));foreach(double m in new[]{120,180,320})check(a,m,Story.Unknown,"sem registro de cobertura");Directory.Delete(dir,true);
  }
 }
}
