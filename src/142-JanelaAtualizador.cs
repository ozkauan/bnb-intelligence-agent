using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  internal string UpdaterFolder=Application.StartupPath;bool updaterBusy;
  // A notice once per opening, never a window: nothing here may stop the monitor.
  Control UpdaterButton(){
   var once=new Timer{Interval=20000};once.Tick+=delegate{once.Stop();if(!closing)Guard("Atualizador",UpdaterNotice);};once.Start();Disposed+=delegate{once.Dispose();};
   return B("Atualizador",ShowUpdater,Tone.Quiet,"download");
  }
  internal void UpdaterNotice(){if(Updater.Look(UpdaterFolder)==Updater.State.Old)Notify("O atualizador deste computador precisa ser trocado para receber versões maiores. Abra Configurações › Atualizador.","download",Theme.Amber);}
  async void ShowUpdater(){
   if(updaterBusy)return;Updater.State s;try{s=Updater.Look(UpdaterFolder);}catch(Exception e){Say("Não foi possível ler o atualizador: "+e.Message,"Atualizador");return;}
   if(s!=Updater.State.Old){Say(Updater.Text(s),"Atualizador");return;}
   if(!Confirm(Updater.Text(s)+"\n\nTrocar agora? O novo é conferido neste computador antes de entrar, e o atual fica guardado. O programa, a versão, as carteiras e o histórico não mudam, e nada é reiniciado.\n\nPara desfazer, feche o programa e execute "+Updater.Restore+", na pasta do aplicativo.","Trocar o atualizador","Trocar"))return;
   updaterBusy=true;string issue;try{issue=await Task.Run(()=>Updater.Install(UpdaterFolder));}finally{updaterBusy=false;}
   if(closing)return;if(issue==null)Notify("Atualizador trocado. Ele começa a valer na próxima abertura.","check",Theme.Green);else Say(issue+"\n\nO atualizador atual continua valendo.","Atualizador");
  }
 }
}
