using System;using System.IO;using System.Linq;using System.Threading;using System.Windows.Forms;
namespace BNBIntelligence {
 // Compilado junto com o codigo de cada versao (526, 527 e a candidata) para gravar e reler a mesma pasta de dados ficticios.
 // Passo.exe <pasta> <segundos> <opcoes>: compra = abre uma posicao; gb5 = limite de 5 GB; morto = cai sem fechar; param = outro alvo
 public partial class MainForm {
  internal static int Step(string data,int seconds,string opts){
   System.Net.WebRequest.DefaultWebProxy=null;System.Net.ServicePointManager.DefaultConnectionLimit=32;string log=Path.Combine(data,"diagnosticos-v57");Directory.CreateDirectory(data);
   using(var net=new FakeNet()){
    net.Reserve=1e18;net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});DiagnosticsLog.Close();DiagnosticsLog.Init(log);PublicApi.ResetLimits();var f=new MainForm(true,data);
    if(opts.Contains("param"))f.autoTP.Value+=5;if(opts.Contains("gb5")){f.Prefs.LogsGb=5;f.SavePrefs();f.SavePrefsNow();}
    f.autoScan.Checked=f.exitSwitch.Checked=true;f.autoPaper.Checked=false;f.CaptureConfiguration();if(opts.Contains("compra")&&f.books[W].Positions.Count==0){f.Hold(W);f.SellCore(f.book.Positions[0],f.tokens[CA],.5,"venda parcial ficticia",true);}
    f.HealthHeartbeat("Inicio");var end=DateTime.UtcNow.AddSeconds(seconds);while(DateTime.UtcNow<end){Wait(f.Scan());f.Pass();f.HealthHeartbeat("Heartbeat");Thread.Sleep(3000);}
    f.SaveAll();var b=f.books[W];Func<double,string> n=x=>x.ToString("0.######",System.Globalization.CultureInfo.InvariantCulture);
    Console.WriteLine("ESTADO build="+BuildNumber+" motor="+ObservationResearch.CurrentEngine+" caixa="+n(b.Cash)+" posicoes="+string.Join("+",b.Positions.Select(p=>p.Address.Substring(0,8)+":"+n(p.Qty)+":"+n(p.Cost)))+" operacoes="+b.History.Count+" trecho="+n(f.stability.Current==null?0:f.stability.Current.Length.TotalHours)+" coorte="+f.lastRun.Run.Cohort+" veredito="+f.updateVerdict.Change+" gb="+f.Prefs.LogsGb+" cota="+DiagnosticsLog.Quota/1073741824);
    Console.WriteLine("  "+f.stability.Verdict+" | "+f.stability.Observation);foreach(var s in f.stability.Data.Stops)Console.WriteLine("  parada: "+s.Reason+" "+s.Detail+" "+n(s.Hours));
    if(opts.Contains("morto")){f.SaveStability();Console.Out.Flush();DiagnosticsLog.Flush();Thread.Sleep(1500);System.Diagnostics.Process.GetCurrentProcess().Kill();}
    f.closing=true;f.HealthHeartbeat("Encerramento");f.SaveStability();DiagnosticsLog.Close();Thread.Sleep(1200);
   }return 0;
  }
 }
 static class Passo {[STAThread]static int Main(string[] a){Application.EnableVisualStyles();int code=1;var t=new System.Windows.Forms.Timer{Interval=1};t.Tick+=delegate{t.Stop();try{code=MainForm.Step(a[0],int.Parse(a[1]),a.Length>2?a[2]:"");}catch(Exception e){Console.WriteLine(e);}Console.Out.Flush();Environment.Exit(code);};t.Start();Application.Run();return code;}}
}
