using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // Where the corrected scanner meets the window. It only needs to hear the reason of each refusal, to know who is worth asking again. With the option off, nothing is kept.
 public partial class MainForm {
  partial void FreshStart(){Moments.Listen("scanner corrigido",FreshHear);}
  // In the flow of who decided: it takes a note and leaves.
  void FreshHear(Moment m){if((m.Kind==MomentKind.Refusal||m.Kind==MomentKind.Decision)&&PublicApi.PlanOn)PublicApi.Plan.Judged(m.Address,m.Reason,m.Kind==MomentKind.Refusal,m.At);}
  partial void FreshClose(){Moments.Silence("scanner corrigido");}
  // Off, the window is the same as before, like the other experiments.
  partial void FreshReport(List<StudyReport> to){if(PublicApi.PlanOn)to.Add(new StudyReport{Front="P1.1-C",Title="Scanner corrigido",Text=FreshText()});}
  internal static string FreshText(){
   var p=PublicApi.Plan;var b=new StringBuilder("Ligado: o agente vê os tokens deste scanner, em coorte própria. Os filtros de mercado e de segurança são os mesmos.\r\n\r\n");
   foreach(var x in p.Pages)b.Append((x.Name==ScanPlan.NewPools?"Pools novos":"Tendência")+": "+x.Got+" páginas recebidas e "+x.Failed+" falhas, no ritmo de "+x.Every+" s"+(x.InRow>0?". Falhando agora, e a página anterior continua valendo":"")+".\r\n");
   b.Append("Último ciclo: "+p.Tracked+" acompanhados, "+p.Listed+" nas páginas e listas, "+p.Again+" nas vagas que sobraram, "+p.Waiting+" esperando, em "+p.Requests+" pedidos de até 30 tokens.\r\n");
   b.Append("Desde que o programa abriu: "+p.Cycles+" ciclos, "+p.Rescued+" consultas em vagas que hoje ficam vazias e "+p.Held+" tokens mantidos depois de um pedido sem resposta.\r\n\r\nCada diferença em relação ao scanner de sempre está em motor_experimental.csv. Ver um token antes não quer dizer que ele seja melhor.");return b.ToString();
  }
 }
}
