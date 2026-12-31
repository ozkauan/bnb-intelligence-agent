using System;using System.IO;using System.Linq;using System.Threading;using System.Windows.Forms;
namespace BNBIntelligence {
 // Compilado junto com o codigo de cada versao (526, 527 e a candidata) para gravar e reler a mesma pasta de dados ficticios.
 // Passo.exe <pasta> <segundos> <opcoes>: compra = abre uma posicao; gb5 = limite de 5 GB; morto = cai sem fechar; param = outro alvo
 // motor = liga as opcoes experimentais do motor, quando a versao as tem; venda = vende a posicao aberta
 // estudos = liga todos os estudos que a versao conhece, com fontes simuladas que falham. Por reflexao, porque a 526 nao tem nenhum deles
 public partial class MainForm {
  static void AllOn(MainForm f){
   var all=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic;Func<string,Type> type=n=>typeof(MainForm).Assembly.GetType("BNBIntelligence."+n);
   foreach(var p in new[]{new[]{"SpareChain","MainForm+HostileChain"},new[]{"SpareWeb","HostileWeb"}})if(type(p[0])!=null){var made=type(p[1]).GetConstructors()[0];type(p[0]).GetField("Now",all).SetValue(null,made.Invoke(made.GetParameters().Select(x=>x.DefaultValue).ToArray()));}
   var on=(System.Collections.Generic.Dictionary<string,bool>)typeof(UiPrefs).GetField("Studies").GetValue(f.Prefs);foreach(object s in (Array)type("Studies").GetField("All").GetValue(null))on[(string)s.GetType().GetField("Key").GetValue(s)]=true;
   type("Studies").GetMethod("Use",all).Invoke(null,new object[]{on});f.SavePrefs();f.SavePrefsNow();
  }
  // As partes da P1.1 que a 526, a 527 e a transicao nao tem.
  static System.Reflection.MethodInfo Newer(string name){return typeof(MainForm).GetMethod(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);}
  static void EngineOn(MainForm f){var set=Newer("SetEngine");if(set==null)throw new Exception("esta versao nao tem opcoes do motor");foreach(string k in new[]{"filas_saida","scanner_corrigido"}){object no=set.Invoke(f,new object[]{k,true});if(no!=null)throw new Exception("opcao "+k+": "+no);}}
  static string Proven(MainForm f){var m=Newer("IntegrityHold");return m==null?"nd":m.Invoke(f,new object[]{W})==null?"sim":"nao";}
  internal static int Step(string data,int seconds,string opts){
   System.Net.WebRequest.DefaultWebProxy=null;System.Net.ServicePointManager.DefaultConnectionLimit=32;string log=Path.Combine(data,"diagnosticos-v57");Directory.CreateDirectory(data);
   using(var net=new FakeNet()){
    net.Reserve=1e18;net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});DiagnosticsLog.Close();DiagnosticsLog.Init(log);PublicApi.ResetLimits();var f=new MainForm(true,data);
    if(opts.Contains("param"))f.autoTP.Value+=5;if(opts.Contains("gb5")){f.Prefs.LogsGb=5;f.SavePrefs();f.SavePrefsNow();}
    if(opts.Contains("estudos"))AllOn(f);if(opts.Contains("motor"))EngineOn(f);
    f.autoScan.Checked=f.exitSwitch.Checked=true;f.autoPaper.Checked=false;f.CaptureConfiguration();if(opts.Contains("compra")&&f.books[W].Positions.Count==0){f.Hold(W);f.SellCore(f.book.Positions[0],f.tokens[CA],.5,"venda parcial ficticia",true);}
    f.HealthHeartbeat("Inicio");var end=DateTime.UtcNow.AddSeconds(seconds);while(DateTime.UtcNow<end){Wait(f.Scan());f.Pass();f.HealthHeartbeat("Heartbeat");Thread.Sleep(3000);}
    // A janela nao aparece aqui, entao a comparacao com o historico permanente, que ela faz ao abrir, e chamada direto.
    var cross=Newer("CrossCheck");if(cross!=null){if(!f.journal.Store.Flush(15000))throw new Exception("historico");Wait((System.Threading.Tasks.Task)cross.Invoke(f,null));}
    if(opts.Contains("venda")){f.InBook(W,()=>{var t=Safe(Quote(PoolA,1.2));f.tokens[CA]=t;f.TrackQuotes(new[]{t});f.SellCore(f.book.Positions[0],t,1,"venda final ficticia",true);});if(f.books[W].Positions.Count>0)throw new Exception("nao vendeu");}
    f.SaveAll();var b=f.books[W];Func<double,string> n=x=>x.ToString("0.######",System.Globalization.CultureInfo.InvariantCulture);
    Console.WriteLine("ESTADO build="+BuildNumber+" motor="+ObservationResearch.CurrentEngine+" caixa="+n(b.Cash)+" posicoes="+string.Join("+",b.Positions.Select(p=>p.Address.Substring(0,8)+":"+n(p.Qty)+":"+n(p.Cost)))+" operacoes="+b.History.Count+" trecho="+n(f.stability.Current==null?0:f.stability.Current.Length.TotalHours)+" coorte="+f.lastRun.Run.Cohort+" integra="+Proven(f)+" veredito="+f.updateVerdict.Change+" gb="+f.Prefs.LogsGb+" cota="+DiagnosticsLog.Quota/1073741824+" pastas="+string.Join("+",Directory.Exists(Path.Combine(data,"estudos-cadeia"))?Directory.GetFileSystemEntries(Path.Combine(data,"estudos-cadeia")).Select(Path.GetFileName).OrderBy(x=>x).ToArray():new string[0]));
    Console.WriteLine("  "+f.stability.Verdict+" | "+f.stability.Observation);foreach(var s in f.stability.Data.Stops)Console.WriteLine("  parada: "+s.Reason+" "+s.Detail+" "+n(s.Hours));
    if(opts.Contains("morto")){f.SaveStability();Console.Out.Flush();DiagnosticsLog.Flush();Thread.Sleep(1500);System.Diagnostics.Process.GetCurrentProcess().Kill();}
    f.closing=true;f.HealthHeartbeat("Encerramento");f.SaveStability();DiagnosticsLog.Close();Thread.Sleep(1200);
   }return 0;
  }
 }
 static class Passo {[STAThread]static int Main(string[] a){Application.EnableVisualStyles();int code=1;var t=new System.Windows.Forms.Timer{Interval=1};t.Tick+=delegate{t.Stop();try{code=MainForm.Step(a[0],int.Parse(a[1]),a.Length>2?a[2]:"");}catch(Exception e){Console.WriteLine(e);}Console.Out.Flush();Environment.Exit(code);};t.Start();Application.Run();return code;}}
}
