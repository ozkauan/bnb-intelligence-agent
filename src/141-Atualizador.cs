using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace BNBIntelligence {
 // The updater is a script beside the program, and the one already installed accepts at most 2 MiB of code and never replaces itself. This version of the program
 // carries the new one, covered by the same signature that the old updater checked. It is only installed when the person asks, and only over a file known byte by byte.
 static partial class Updater {
  public enum State {Absent,Current,Old,Unknown}
  public const string Name="Atualizador.ps1",Mark="BNB-Atualizador/2",Restore="Restaurar-atualizador.cmd";
  // SHA-256 of the updaters that were distributed. Any other content is somebody's own change, and is left alone.
  static readonly string[] Known={"ba78de32f1154a84590f94f467b5021c77d374f0951cc614438b97f8607e1937"};
  const string RestoreText="@echo off\r\ncd /d \"%~dp0\"\r\nif not exist \".atualizador\\atualizador-anterior.ps1\" (\r\n  echo Nao ha atualizador anterior guardado.\r\n  pause\r\n  exit /b 1\r\n)\r\ncopy /y \".atualizador\\atualizador-anterior.ps1\" Atualizador.ps1 >nul\r\nif errorlevel 1 (echo Nao foi possivel restaurar. Feche o agente e tente de novo.) else (echo Atualizador anterior restaurado. Agent.cs e os dados nao mudaram.)\r\npause\r\n";

  public static byte[] Bytes{get{return Encoding.ASCII.GetBytes(Script);}}
  static string Hash(byte[] b){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(b)).Replace("-","").ToLowerInvariant();}
  public static State Look(string dir){
   string path=Path.Combine(dir,Name);if(!File.Exists(path)||!File.Exists(Path.Combine(dir,"Agent.cs"))||!Directory.Exists(Path.Combine(dir,".atualizador")))return State.Absent;
   string now=Hash(File.ReadAllBytes(path));return now==Hash(Bytes)?State.Current:Known.Contains(now)?State.Old:State.Unknown;
  }
  public static string Text(State s){switch(s){
   case State.Current:return "Atualizador 2: recebe código de até 16 MiB.";
   case State.Old:return "Atualizador antigo: para em 2 MiB de código. As próximas versões grandes precisam do novo.";
   case State.Unknown:return "O Atualizador.ps1 desta pasta não é um dos distribuídos, então o programa não mexe nele. Para trocar, use o ZIP do repositório.";
   default:return "Sem atualizador nesta pasta.";}}

  static void Put(string path,byte[] b){using(var f=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.None)){f.Write(b,0,b.Length);f.Flush(true);}if(Hash(File.ReadAllBytes(path))!=Hash(b))throw new IOException("O arquivo gravado não confere: "+Path.GetFileName(path));}
  // Runs the new script beside the old one, asking it only to check itself in this folder. It changes nothing.
  static string Probe(string script,string dir){
   var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),"-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \""+script+"\" -Verificar -Pasta \""+Path.Combine(dir,".")+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
   using(var p=Process.Start(info)){var read=p.StandardOutput.ReadToEndAsync();if(!p.WaitForExit(60000)){try{p.Kill();}catch(Exception){}return "a conferência passou de 60 segundos";}string text=read.Result.Trim();return p.ExitCode==0&&text.Contains(Mark+" pronto")?null:text.Length==0?"código "+p.ExitCode:text;}
  }
  // Null when it is done. In any failure the old updater keeps working, and the answer says why.
  public static string Install(string dir,Func<string,string,string> probe=null){
   string path=Path.Combine(dir,Name),state=Path.Combine(dir,".atualizador"),fresh=Path.Combine(state,"atualizador-novo.ps1"),kept=Path.Combine(state,"atualizador-anterior.ps1");bool held=false;
   using(var one=new System.Threading.Mutex(false,@"Local\BNBIntelligenceUpdater"))try{
    try{held=one.WaitOne(0);}catch(System.Threading.AbandonedMutexException){held=true;}if(!held)return "O atualizador está em execução. Tente de novo em um minuto.";
    var found=Look(dir);if(found==State.Current)return null;if(found!=State.Old)return Text(found);
    byte[] before=File.ReadAllBytes(path),wanted=Bytes;Put(fresh,wanted);string issue=(probe??Probe)(fresh,dir);if(issue!=null)return "O atualizador novo não passou na conferência deste computador: "+issue;
    if(Hash(File.ReadAllBytes(fresh))!=Hash(wanted))return "O arquivo do atualizador novo mudou durante a conferência.";
    Put(kept,before);Put(Path.Combine(dir,Restore),Encoding.ASCII.GetBytes(RestoreText));
    File.Replace(fresh,path,null); // one step for the file system: either the old file or the whole new one
    if(Hash(File.ReadAllBytes(path))!=Hash(wanted)){Put(path,before);return "O arquivo trocado não conferiu, e o anterior voltou.";}
    try{File.AppendAllText(Path.Combine(state,"log.txt"),DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" Atualizador trocado pelo 2, a pedido do usuario. O anterior esta em .atualizador\\atualizador-anterior.ps1.\r\n");}catch(Exception){}
    return null;
   }catch(Exception e){return "Não foi possível trocar o atualizador: "+e.Message;}
   finally{try{File.Delete(fresh);}catch(Exception){}if(held)one.ReleaseMutex();}
  }
 }
}
