using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 public class NetworkExperiment{
  public NetworkRow Initial;public double Budget,Gas,Cost,Slip,Tax,Qty;
  public static bool Same(NetworkRow a,NetworkRow b){return a!=null&&b!=null&&a.Chain==b.Chain&&a.Pair==b.Pair&&a.Address==b.Address&&a.Dex==b.Dex;}
  public double? Exit(NetworkRow quote){
   if(!Same(Initial,quote)||quote.Seen<=Initial.Seen||!(quote.Liquidity>0)||!(quote.Price>0))return null;
   return PaperMath.Sell(quote.Price*Qty,Gas,Cost,Slip,Tax,quote.Liquidity,false)-Budget;
  }
 }
 public partial class MainForm{
  void Sandbox(TabPage page,DataGridView grid){
   var trials=new List<NetworkExperiment>();
   var list=G("Rede","Ativo","Par","Início","Valor","Gas/lado","Resultado USD","Estado");list.Dock=DockStyle.Bottom;list.Height=144;
   NumericUpDown gasTrial=N(.06m,1000),feeTrial=N(.8m,99),slipTrial=N(1,99),taxTrial=N(0,99);var sizeTrial=N(5,100000,.01m);
   Action<bool> simulate=enter=>{
    var q=grid.SelectedRows.Count==0?null:grid.SelectedRows[0].Tag as NetworkRow;
    if(q==null||!(q.Liquidity>0)||DateTime.UtcNow-q.Seen>TimeSpan.FromSeconds(30))throw new Exception("Selecione um par com liquidez após uma busca recente.");
    int ix=trials.FindIndex(x=>x!=null&&NetworkExperiment.Same(x.Initial,q));
    if(enter){
     if(ix>=0)throw new Exception("Já existe uma simulação aberta para este par.");
     var exp=new NetworkExperiment{Initial=q,Budget=(double)sizeTrial.Value,Gas=(double)gasTrial.Value,Cost=(double)feeTrial.Value,Slip=(double)slipTrial.Value,Tax=(double)taxTrial.Value};
     exp.Qty=PaperMath.Buy(exp.Budget,exp.Gas,exp.Cost,exp.Slip,exp.Tax,q.Liquidity)/q.Price;
     if(!(exp.Qty>0))throw new Exception("Entrada insuficiente para os custos.");
     trials.Add(exp);list.Rows.Add(q.Chain,q.Symbol,q.Pair,q.Seen.ToLocalTime().ToString("HH:mm:ss"),USD(exp.Budget),USD(exp.Gas),"ND","Aberta");
     DiagnosticsLog.Write("network_paper","rede,ca,par,evento,preco,entrada,gas,taxa,desvio,imposto,pnl",q.Chain,q.Address,q.Pair,"Abertura",q.Price,exp.Budget,exp.Gas,exp.Cost,exp.Slip,exp.Tax,null);
    }else{
     if(ix<0)throw new Exception("Selecione no resultado de busca o mesmo contrato, par, rede e DEX da simulação.");
     var exp=trials[ix];double? pnl=exp.Exit(q);
     if(!pnl.HasValue)throw new Exception("Atualize a busca para usar uma nova cotação do mesmo par.");
     list.Rows[ix].Cells[6].Value=USD(pnl);list.Rows[ix].Cells[7].Value="Encerrada";trials[ix]=null;
     DiagnosticsLog.Write("network_paper","rede,ca,par,evento,preco,entrada,gas,taxa,desvio,imposto,pnl",q.Chain,q.Address,q.Pair,"Saída",q.Price,exp.Budget,exp.Gas,exp.Cost,exp.Slip,exp.Tax,pnl);
    }
   };
   page.Controls.Add(list);
   var form=Flow(L("US$"),sizeTrial,L("Gas US$"),gasTrial,L("Taxa %"),feeTrial,L("Desvio %"),slipTrial,L("Imposto %"),taxTrial);
   form.Dock=DockStyle.Bottom;page.Controls.Add(form);
   var actions=Flow(B("Simular entrada",delegate{simulate(true);}),B("Simular saída",delegate{simulate(false);}),L("Teste manual isolado • custos hipotéticos por lado • refaça a busca para sair • só nesta sessão",9));actions.Dock=DockStyle.Bottom;page.Controls.Add(actions);
  }
 }
}
