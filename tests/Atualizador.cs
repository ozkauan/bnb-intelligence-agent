using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace BNBIntelligence {
 // The new updater carried by the program, and its exchange. The updater itself is tested on Windows by tests/atualizador.
 public partial class MainForm {
  static string Sum(byte[] b){using(var s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(b));}
  static string Shot(string dir){return string.Join("|",Directory.GetFiles(dir,"*",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.Ordinal).Select(x=>x.Substring(dir.Length)+" "+Sum(File.ReadAllBytes(x))));}
  static string UpdaterPlace(byte[] script){
   string dir=Path.Combine(NewFolder(),"área com espaço");Directory.CreateDirectory(Path.Combine(dir,".atualizador"));File.WriteAllText(Path.Combine(dir,"Agent.cs"),"// BuildNumber=\"600\"\n");File.WriteAllText(Path.Combine(dir,"iniciar.cmd"),"@echo off\r\n");
   File.WriteAllText(Path.Combine(dir,".atualizador","maior-versao.txt"),"600");File.WriteAllText(Path.Combine(dir,".atualizador","canal.json"),"{\"repo\":\"teste/canal\"}");if(script!=null)File.WriteAllBytes(Path.Combine(dir,"Atualizador.ps1"),script);return dir;
  }
  static Dictionary<string,Action> TestsAtualizador(){
   bool windows=Path.DirectorySeparatorChar=='\\';Func<string,string,string> good=(script,dir)=>File.Exists(script)&&Directory.Exists(dir)?null:"sem arquivo";
   var old=File.ReadAllBytes(Path.Combine("tests","atualizador","Atualizador-1.ps1"));Func<string,string,string> rest=(shot,dir)=>string.Join("|",shot.Split('|').Where(x=>!x.Contains("Atualizador.ps1")&&!x.Contains("atualizador-anterior")&&!x.Contains("Restaurar-atualizador")&&!x.Contains("log.txt")));
   return new Dictionary<string,Action>{
    {"atualizador embutido",()=>{
     var file=File.ReadAllBytes(Path.Combine("atualizador","Atualizador.ps1"));Check(Sum(file)==Sum(Updater.Bytes),"o Atualizador.ps1 do programa e o da pasta atualizador sao diferentes: rode atualizador/embutir.ps1");Check(file.All(b=>b<128&&b!=13),"so ASCII e sem CR");
     string text=Encoding.ASCII.GetString(file);Check(text.StartsWith("# "+Updater.Mark,StringComparison.Ordinal)&&File.ReadAllText(Path.Combine("atualizador","empacotar.ps1")).Contains("'"+Updater.Mark+"'"),"marca procurada na publicacao");
     foreach(string s in new[]{"$MaxCodigo=16777216;$MaxPacote=6291456","$MaxCodigo1=2097152"})Check(text.Contains(s),s);string pack=File.ReadAllText(Path.Combine("atualizador","empacotar.ps1"));Check(pack.Contains("$Limite1=2097152;$Limite2=16777216;$LimitePacote=6291456"),"os limites da publicacao e do atualizador sao os mesmos");}},
    {"atualizador reconhecido",()=>{
     Check(Updater.Look(UpdaterPlace(old))==Updater.State.Old,"antigo");Check(Updater.Look(UpdaterPlace(Updater.Bytes))==Updater.State.Current,"novo");Check(Updater.Look(UpdaterPlace(old.Concat(new byte[]{10}).ToArray()))==Updater.State.Unknown,"alterado");
     Check(Updater.Look(UpdaterPlace(null))==Updater.State.Absent&&Updater.Look(NewFolder())==Updater.State.Absent,"sem atualizador");}},
    {"atualizador troca",()=>{
     string dir=UpdaterPlace(old),before=Shot(dir);string issue=Updater.Install(dir,windows?null:good);Check(issue==null,"troca: "+issue);Check(Updater.Look(dir)==Updater.State.Current,"depois da troca");
     Check(Sum(File.ReadAllBytes(Path.Combine(dir,".atualizador","atualizador-anterior.ps1")))==Sum(old),"anterior guardado");Check(File.Exists(Path.Combine(dir,Updater.Restore))&&!File.Exists(Path.Combine(dir,".atualizador","atualizador-novo.ps1")),"arquivo para desfazer, e sem sobra");
     Check(rest(before,dir)==rest(Shot(dir),dir),"o resto da pasta mudou");string again=Shot(dir);Check(Updater.Install(dir,good)==null&&again==Shot(dir),"repetir nao muda nada");
     if(windows){var i=new System.Diagnostics.ProcessStartInfo("cmd.exe","/c \"\""+Path.Combine(dir,Updater.Restore)+"\" <nul >nul\""){UseShellExecute=false,CreateNoWindow=true};using(var p=System.Diagnostics.Process.Start(i))p.WaitForExit();Check(Updater.Look(dir)==Updater.State.Old,"desfeito pelo arquivo .cmd");Check(Updater.Install(dir)==null&&Updater.Look(dir)==Updater.State.Current,"trocado de novo");}}},
    {"atualizador troca recusada",()=>{
     Action<string,byte[],Func<string,string,string>> stays=(what,script,probe)=>{string dir=UpdaterPlace(script),before=Shot(dir);string issue=Updater.Install(dir,probe);Check(issue!=null,what+": aceitou");Check(before==Shot(dir),what+": mudou arquivos. "+issue);};
     stays("conferencia que falha",old,(s,d)=>"sem compilador");stays("conferencia que quebra",old,(s,d)=>{throw new IOException("falha simulada");});stays("atualizador alterado",old.Concat(new byte[]{10}).ToArray(),good);stays("sem atualizador",null,good);
     // The new file is damaged on the disk between the check and the exchange.
     {string dir=UpdaterPlace(old);string issue=Updater.Install(dir,(s,d)=>{File.WriteAllText(s,"estragado");return null;});Check(issue!=null&&Updater.Look(dir)==Updater.State.Old,"arquivo estragado: "+issue);}
     if(windows){string dir=UpdaterPlace(old);using(File.Open(Path.Combine(dir,"Atualizador.ps1"),FileMode.Open,FileAccess.Read,FileShare.Read)){string issue=Updater.Install(dir,good);Check(issue!=null,"arquivo em uso");}Check(Updater.Look(dir)==Updater.State.Old,"arquivo em uso, continua o antigo");
      dir=UpdaterPlace(old);File.Delete(Path.Combine(dir,"Agent.cs"));File.WriteAllText(Path.Combine(dir,"Agent.cs"),"x");File.WriteAllText(Path.Combine(dir,".atualizador","maior-versao.txt"),"lixo");string bad=Updater.Install(dir);Check(bad!=null&&bad.Contains("ilegivel")&&Updater.Look(dir)==Updater.State.Old,"conferencia real que falha: "+bad);}
     using(var m=new System.Threading.Mutex(false,@"Local\BNBIntelligenceUpdater")){var ready=new System.Threading.ManualResetEvent(false);var end=new System.Threading.ManualResetEvent(false);var t=new System.Threading.Thread(()=>{m.WaitOne();ready.Set();end.WaitOne();m.ReleaseMutex();});t.Start();ready.WaitOne();try{stays("atualizador em execucao",old,good);}finally{end.Set();t.Join();}}}},
    {"atualizador na tela",()=>{
     foreach(var c in new[]{new{S=old,N=1},new{S=Updater.Bytes,N=0},new{S=old.Concat(new byte[]{10}).ToArray(),N=0}}){string dir=UpdaterPlace(c.S);using(var f=Open(NewFolder())){f.UpdaterFolder=dir;int before=f.notices.Count;string shot=Shot(dir);f.UpdaterNotice();Check(f.notices.Count-before==c.N,"avisos "+(f.notices.Count-before));Check(shot==Shot(dir),"o aviso nao muda arquivos");f.closing=true;}}}}
   };
  }
 }
}
