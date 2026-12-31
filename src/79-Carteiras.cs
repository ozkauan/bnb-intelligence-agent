using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // One reading of one wallet. The header, the portfolio, the limits and the comparison show these same numbers.
 public sealed class WalletView {
  public string Name;public bool Operating;
  public double Cash,Allocated,Realized,Today,Session,Exposure,Pending,Isolated;public double? Equity,OpenPnl,Drawdown,LastConfirmed;public DateTime LastConfirmedAt;
  // Isolated = cost of the positions in quarantine. They count as zero in Equity and stay out of OpenPnl: there is no gain or loss before the proof.
  public int Positions,Places,PendingCount,Unvalued,Trades;public TimeSpan PendingFor;public string Issue,Halt;
 }

 public partial class MainForm {
  internal WalletView Wallet(string name){
   var b=books[name];var now=DateTime.UtcNow;var w=new WalletView{Name=name,Operating=ActiveBookNames().Contains(name),Cash=b.Cash,Positions=b.Positions.Count,Trades=b.History.Count,Realized=Realized(b.History),Today=Today(b),Session=Realized(b.History.Where(InSession))};
   double value=0;foreach(var p in b.Positions){
    w.Allocated+=p.Cost;var mark=RiskValue(p);if(!mark.HasValue)w.Unvalued++;else{value+=mark.Value;if(mark.Value==0&&Isolated(p)&&!MarkValue(p).HasValue)w.Isolated+=p.Cost;}w.Exposure+=Math.Max(p.Cost,mark??0);
    if(p.Suspicion!=null){w.PendingCount++;w.Pending+=p.Cost;var since=now-p.Suspicion.Since.ToUniversalTime();if(since>w.PendingFor)w.PendingFor=since;}
   }
   if(w.Unvalued==0){w.Equity=w.Cash+value;w.OpenPnl=value-w.Allocated+w.Isolated;double peak=Math.Max(b.HighWater,b.Cash+w.Allocated);if(peak>0)w.Drawdown=Math.Max(0,(1-w.Equity.Value/peak)*100);}
   var last=b.Equity.LastOrDefault(x=>!x.Pending.HasValue);if(last!=null){w.LastConfirmed=last.Value;w.LastConfirmedAt=last.Time.ToUniversalTime();}
   ViewBook(name,()=>{w.Places=MaxPositions(name);w.Issue=BookIssue(b,InitialCash(name))??IntegrityHold(name);w.Halt=RiskStop();});return w;
  }

  // ---- Which wallet is on the screen. The agent's wallet is chosen only in strategyMode; nothing here changes it, the queue or a position.
  CheckBox followWallet;bool selectingWallet;
  string ShownWallet(){return Convert.ToString(portfolioView.SelectedItem);}
  // With three separate profiles, any of them counts as the agent's.
  string AgentWallet(){var active=ActiveBookNames();return active.Length==0?PortfolioRules.Shared:active.Contains(ShownWallet())?ShownWallet():active[0];}
  bool WalletDiffers(){return !ActiveBookNames().Contains(ShownWallet());}
  void ShowWallet(string name){if(!books.ContainsKey(name))return;bool old=selectingWallet;selectingWallet=true;try{portfolioView.SelectedItem=name;}finally{selectingWallet=old;}}
  void SyncWallet(){if(!followWallet.Checked)return;string name=AgentWallet();if(walletBefore!=null)walletBefore=ActiveBookNames().Contains(walletBefore)?walletBefore:name;else ShowWallet(name);}
  // The person chose a wallet to look at. One that the agent does not use turns the following off, and the screen says so until it is turned on again.
  void WalletPicked(string name){
   walletBefore=null;if(WalletDiffers()){if(followWallet.Checked)followWallet.Checked=false;Notify("Só a exibição mudou para "+Names.Label(name)+". O agente continua em "+AgentLabel()+".","eye",Theme.Cyan,false);}
   SaveWalletPrefs();
  }
  string AgentLabel(){var active=ActiveBookNames();return active.Length==1?Names.Label(active[0]):active.Length+" carteiras separadas";}
  void SaveWalletPrefs(){if(Prefs.FollowWallet==followWallet.Checked&&Prefs.Wallet==ShownWallet())return;Prefs.FollowWallet=followWallet.Checked;Prefs.Wallet=ShownWallet();SavePrefs();}
  void FollowChanged(){if(followWallet.Checked)SyncWallet();SaveWalletPrefs();lastBar=DateTime.MinValue;UpdateLiveUi();RenderBook();}
  // After a restart: the agent's wallet, or the one chosen by the person when the following is off.
  void RestoreWalletView(){if(followWallet.Checked)SyncWallet();else if(Prefs.Wallet!=null&&books.ContainsKey(Prefs.Wallet))ShowWallet(Prefs.Wallet);}

  // The order screen works on the manual wallet. When it is left, the wallet that was on the screen comes back. After a manual purchase the manual
  // wallet stays while the portfolio is open, so that the new position can be seen.
  string walletBefore;int manualTrades;
  void VisitManual(){if(ShownWallet()!="Legado/manual"){walletBefore=ShownWallet();manualTrades=books["Legado/manual"].History.Count;}ShowWallet("Legado/manual");}
  void RestoreWallet(bool leaving=false){
   if(walletBefore==null)return;bool manual=ShownWallet()=="Legado/manual",traded=books["Legado/manual"].History.Count!=manualTrades;
   if(manual&&traded&&!(leaving&&followWallet.Checked)){if(!followWallet.Checked)walletBefore=null;return;}
   string back=walletBefore;walletBefore=null;if(manual)ShowWallet(back);
  }
 }
}
