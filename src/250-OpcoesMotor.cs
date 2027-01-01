using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Round P1.1: corrections that change what the engine sees or when it acts. All of them begin off, and off means the code of before, line by line.
 // On, the key of the option enters ReplayKey, so the parameters, the orders, the replay and the cohort separate by themselves. Off again, everything goes back to the earlier cohort.
 public sealed class EngineOption {public string Key,Front,Title,Note;}
 public static class EngineLab {
  public const string ExitQueues="filas_saida",Scanner="scanner_corrigido",Clock="relogio_protegido";
  public static readonly EngineOption[] All={
   new EngineOption{Key=ExitQueues,Front="P1.1-B",Title="Filas separadas para as saídas",Note="Uma recusa recebida pelo scanner deixa de calar o monitor das posições. Muda quando uma posição é avaliada."},
   new EngineOption{Key=Scanner,Front="P1.1-C",Title="Scanner corrigido",Note="Renova a página de pools novos no ritmo previsto e organiza os candidatos. Muda quais tokens o agente vê."},
   new EngineOption{Key=Clock,Front="P2",Title="Saídas com o relógio que volta",Note="Se o Windows atrasar a hora, as saídas continuam no mesmo ritmo em vez de esperar a hora antiga. Com o relógio certo nada muda."}};
  static volatile string[] chosen=new string[0];
  public static string[] Chosen{get{return chosen.ToArray();}}
  public static bool Any{get{return chosen.Length>0;}}
  public static bool On(string key){if(!All.Any(x=>x.Key==key))throw new ArgumentException("opcao desconhecida: "+key);return Array.IndexOf(chosen,key)>=0;}
  // Read from many threads, so the list is replaced and never changed. The order is the one of All, and an option that this version does not know is not on.
  internal static void Use(IEnumerable<string> keys){var want=new HashSet<string>(keys??new string[0],StringComparer.Ordinal);chosen=All.Select(x=>x.Key).Where(want.Contains).ToArray();}
  public static string Names{get{return string.Join(",",chosen);}}
  // The end of ReplayKey. Empty with everything off: the key is the same as in the versions before these options, character by character.
  internal static string Suffix{get{var on=chosen;return on.Length==0?"":"|motor="+string.Join(",",on);}}
  // One line each time an option made the engine act differently from the reference, with what the reference would have done. What did not change is not written.
  public static void Differ(string option,string what,string address,string reference,string now){if(On(option))DiagnosticsLog.Write("motor_experimental","opcao,situacao,ca,referencia,experimental",option,what,address??"",reference??"",now??"");}
 }

 public sealed class EngineChoice {public string[] On;}
 public partial class MainForm {
  string EnginePath(){return Path.Combine(folder,"motor-experimental.json");}bool engineDamaged;readonly Dictionary<string,CheckBox> engineBoxes=new Dictionary<string,CheckBox>(StringComparer.Ordinal);
  // A file that cannot be read turns everything off: the engine goes back to the reference, and says so. No earlier copy is used, because it could turn on what the person turned off.
  void LoadEngine(){
   EngineLab.Use(null);engineDamaged=false;
   try{if(!File.Exists(EnginePath()))return;var c=js.Deserialize<EngineChoice>(ReadText(EnginePath()));if(c==null||c.On==null)throw new InvalidDataException("conteudo invalido");EngineLab.Use(c.On);}
   catch(Exception e){engineDamaged=true;recoveries.Add("Opções experimentais do motor ilegíveis ("+e.GetType().Name+"): todas desligadas. O arquivo foi preservado.");}
  }
  // Like any other parameter of the engine: purchases stop, the orders in the queue are dropped and the next ones belong to another cohort. Null = done.
  internal string SetEngine(string key,bool on){
   if(EngineLab.On(key)==on)return null;if(storageFault)return "O armazenamento falhou. Nada mudou.";
   var next=EngineLab.All.Select(x=>x.Key).Where(x=>x==key?on:EngineLab.On(x)).ToArray();
   try{if(engineDamaged&&File.Exists(EnginePath()))File.Move(EnginePath(),EnginePath()+".ilegivel-"+DateTime.UtcNow.ToString("yyyyMMddHHmmss",System.Globalization.CultureInfo.InvariantCulture));engineDamaged=false;Atomic(EnginePath(),js.Serialize(new EngineChoice{On=next}));}
   catch(Exception e){return "A escolha não pôde ser gravada ("+e.GetType().Name+"). Nada mudou.";}
   if(autoPaper.Checked)autoPaper.Checked=false;CancelQueues("Opção experimental do motor alterada");EngineLab.Use(next);CaptureConfiguration();Log("Motor experimental: "+(EngineLab.Any?EngineLab.Names:"tudo desligado")+". Auto Paper pausado, e as próximas operações ficam em outra coorte.");return null;
  }
  Control EngineOptions(){
   var box=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,BackColor=Theme.Card,Padding=Theme.Pad(14,8,14,10),Margin=Theme.Pad(0,0,12,12)};
   var h=Heading("Motor experimental");h.Margin=Theme.Pad(0,4,0,2);box.Controls.Add(h);var n=L("Desligado por padrão. Ligar pausa o Auto Paper e começa outra coorte. Continua sendo só simulação.",11.5);n.MaximumSize=new Size(Theme.S(304),0);n.Margin=Theme.Pad(0,0,0,8);box.Controls.Add(n);
   foreach(var o in EngineLab.All){
    var key=o.Key;var title=o.Title;var check=Option(EngineLab.On(key));engineBoxes[key]=check;bool back=false;
    check.CheckedChanged+=delegate{if(back||check.Checked==EngineLab.On(key))return;string issue=check.Checked&&!Confirm("Ligar \""+title+"\"? O Auto Paper é pausado e as próximas operações simuladas ficam em outra coorte, separadas das anteriores.","Motor experimental","Ligar")?"":SetEngine(key,check.Checked);if(issue==null)return;back=true;check.Checked=EngineLab.On(key);back=false;if(issue!="")Say(issue,"Motor experimental");};
    var t=new Toggle(o.Title,check){Margin=Theme.Pad(0,0,0,8)};tips.SetToolTip(t,o.Note);box.Controls.Add(t);
   }return box;
  }
 }
}
