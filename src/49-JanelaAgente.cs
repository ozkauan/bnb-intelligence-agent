using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // ---- Agent control center
  Sections agentPages;StatePanel statePanel;GaugePanel riskPanel;FigureStrip agentFigures;Pipeline pipeline;Timeline timeline;ActionButton startButton;Label funnelSummary,limitSummary;
  Control BuildAgent(){
   amount.Name="EntradaUSD";startButton=B("Iniciar Auto Paper",()=>{if(autoPaper.Checked)PauseAgent();else StartPaper();},Tone.Gold,"play");
   var commands=Strip(startButton,B("Só pesquisar",StartResearch,Tone.Quiet,"eye"),B("Pausar entradas",PauseEntries,Tone.Quiet,"pause"),B("Parada F12",Emergency,Tone.Danger,"octagon-x"),L("Entrada"),new NumberField(amount,104,"US$"),new Picker(strategyMode,220,"Modo"));
   foreach(decimal n in new decimal[]{1,5,10,25}){decimal value=n;var b=B("$"+value,delegate{amount.Value=value;});b.Margin=Theme.Pad(0,0,4,4);amount.ValueChanged+=delegate{b.On=amount.Value==value;b.Invalidate();};b.On=amount.Value==value;commands.Controls.Add(b);commands.Controls.SetChildIndex(b,commands.Controls.Count-2);}
   var switches=Strip(new Toggle("Scanner a cada 30 s",autoScan),new Toggle("Auto Paper",autoPaper),new Toggle("Monitorar saídas",exitSwitch),new Toggle("Auditar com o Auto Paper desligado",researchOnly),new Toggle("Saídas dinâmicas",dynamicExit));switches.Padding=Theme.Pad(0,0,0,4);
   statePanel=new StatePanel{BackColor=Theme.Panel};agentFigures=new FigureStrip(104);pipeline=new Pipeline{BackColor=Theme.Panel,Open=s=>agentPages.Index=1};timeline=new Timeline(()=>events){BackColor=Theme.Panel,Open=OpenAddress};
   riskPanel=new GaugePanel("Uso dos limites de risco"){BackColor=Theme.Panel};var top=new Deck(false,8);top.Add(Frame(statePanel),1,320).Add(Frame(riskPanel),1,320);var flow=new Deck(true,8);flow.Add(Frame(pipeline),1,150).Add(Frame(timeline),1.15,90);var center=new Deck(true,8);center.AddFixed(top,112).Add(Stack(flow,agentFigures),1,240);
   funnelGrid=G("Perfil","Radar","Mercado","Contrato","RPC","Gráfico","Transferências","Setup e custo","2ª cotação","Carteira","Fila").Widths(130).Right(1,2,3,4,5,6,7,8,9,10);funnelBlocks=G("Perfil","Primeiro bloqueio","Tokens").Widths(90,280,50).Right(2);funnelSummary=L("");limitSummary=L("");
   var funnel=new Deck(true,8);funnel.Add(Frame(funnelGrid),1,120).Add(Frame(funnelBlocks),1.4,140);
   var profiles=Stack(funnel,Strip(B("Limites por perfil",ConfigureProfiles,Tone.Quiet,"sliders-horizontal"),B("Atualizar",RenderFunnel,Tone.Quiet,"refresh-cw"),funnelSummary),Strip(limitSummary));
   agentPages=new Sections(new[]{"Central","Funil do ciclo","Limites e custos","Etapas por perfil"},Stack(center,commands,switches),BuildCycleFunnel(),Frame(BuildLimits()),profiles);funnelGrid.Fixed=true;agentPages.Changed=i=>{RenderFunnel();RenderAgent();};RefreshProfileLimits();return agentPages;
  }
  Control BuildLimits(){
   var list=new FlowLayoutPanel{FlowDirection=FlowDirection.LeftToRight,WrapContents=true,AutoScroll=true,Padding=Theme.Pad(12,12,12,12),BackColor=Theme.Panel};Theme.DarkScroll(list);
   Action<string,string,object[]> group=(title,note,fields)=>{
    var box=new TableLayoutPanel{ColumnCount=2,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,BackColor=Theme.Card,Padding=Theme.Pad(14,8,14,10),Margin=Theme.Pad(0,0,12,12),MaximumSize=new Size(Theme.S(340),0)};box.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Theme.S(196)));box.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Theme.S(112)));
    Action<Control> full=c=>{box.Controls.Add(c);box.SetColumnSpan(c,2);};var h=Heading(title);h.Margin=Theme.Pad(0,4,0,2);full(h);var n=L(note,11.5);n.MaximumSize=new Size(Theme.S(304),0);n.Margin=Theme.Pad(0,0,0,8);full(n);
    for(int i=0;i<fields.Length;i+=3){var label=L((string)fields[i],12.5);label.ForeColor=Theme.Text2;box.Controls.Add(label);var f=new NumberField((NumericUpDown)fields[i+1],108,(string)fields[i+2]);f.Margin=Theme.Pad(0,2,0,2);box.Controls.Add(f);}list.Controls.Add(box);
   };
   group("Entrada e custos","Valem para todas as compras simuladas.",new object[]{"Valor da entrada",amount,"US$","Taxa por lado",fee,"%","Gas por lado",gas,"US$","Desvio de preço",slip,"%"});
   group("Saídas","Resultado líquido, depois de todos os custos.",new object[]{"Take profit",autoTP,"%","Stop loss",autoSL,"%","Distância do trailing",trailGap,"pp"});
   group("Risco por carteira","Ao atingir um limite, novas entradas param. As saídas continuam.",new object[]{"Exposição máxima",exposure,"US$","Drawdown máximo",ddLimit,"%","Perda diária máxima",dailyLoss,"US$","Perdas seguidas no dia",lossStreak,""});
   group("Distribuição do token","Bloqueiam a compra quando ultrapassados.",new object[]{"Top holders, máximo",agentTop,"%","Criador, máximo",agentDev,"%"});
   list.Controls.Add(EngineOptions());
   var note2=L("Alterar qualquer valor desta tela pausa o Auto Paper e separa as novas amostras das anteriores. Os filtros do Pulse e do Descobrir são só visuais e não mudam nada aqui.");note2.MaximumSize=new Size(Theme.S(900),0);
   return Stack(list,Strip(B("Limites por perfil",ConfigureProfiles,Tone.Quiet,"sliders-horizontal"),B("Prazos por setup",EditDurations,Tone.Quiet,"clock"),B("Cenários de estresse",ConfigureDesk,Tone.Quiet,"activity")),Strip(note2)).Also(p=>{p.BackColor=Theme.Panel;p.Padding=Theme.Pad(12,4,12,0);foreach(Control c in p.Controls)c.BackColor=Theme.Panel;});
  }
  void RefreshProfileLimits(){if(limitSummary!=null)limitSummary.Text=string.Join("     ",PaperProfile.All.Select(p=>{var x=limits.Profiles[p.Name];return p.Name+": MC "+Fmt.Usd(x.MinMC)+" a "+Fmt.Usd(x.MaxMC)+", "+x.MaxPositions+(x.MaxPositions==1?" posição":" posições");}))+"     Carteira única: até "+limits.SharedMax+" posições";}

  // How many tokens reach each of the engine's steps, and the first rule that stopped the others.
  static readonly string[] StageNames={"Radar","Mercado","Contrato","RPC","Gráfico","Transferências","Setup e custo","2ª cotação","Carteira"};
  void RenderFunnel(){using(ui.Step("Funil"))RenderFunnelNow();}
  void RenderFunnelNow(){
   if(funnelGrid==null||funnelBlocks==null||strategyMode==null||!Showing("Agente")||agentPages==null)return;if(agentPages.Index==1){RenderCycleFunnel(true);return;}if(agentPages.Index==2)return;
   var rows=new List<GridRow>();var blocks=new List<GridRow>();var summary=new List<string>();var total=new int[9];var stopped=Enumerable.Range(0,9).Select(i=>new Dictionary<string,int>()).ToArray();var names=ActiveBookNames();
   foreach(var name in names)ViewBook(name,()=>{
    var stages=new int[9];var blocked=new Dictionary<string,int>();
    foreach(var t in tokens.Values){
     stages[0]++;var gates=new Func<string>[]{()=>MarketPrefilter(t),()=>SecurityGate(t),()=>PaperProfile.RpcWait(t),()=>ChartGate(t),()=>BscGate(t),()=>SetupGate(t),()=>MultiEvidence.QuoteGate(t),()=>Reject(t)};
     string reason=null;int at=0;for(;at<gates.Length;at++){reason=gates[at]();if(reason!=null)break;stages[at+1]++;}
     if(reason!=null){reason=Names.Human(reason);if(reason.StartsWith("Nenhum perfil: ",StringComparison.Ordinal))reason=reason.Substring(15);int n;blocked.TryGetValue(reason,out n);blocked[reason]=n+1;stopped[at+1].TryGetValue(reason,out n);stopped[at+1][reason]=n+1;}
    }
    int queue=queues.ContainsKey(name)?1:0;var row=new GridRow(name,new object[]{Names.Label(name)}.Concat(stages.Cast<object>()).Concat(new object[]{queue}).ToArray());for(int i=1;i<=9;i++)row.Tint(i,stages[i-1]>0?Theme.Green:Theme.Text3);row.Tint(10,queue>0?Theme.Gold:Theme.Text3);rows.Add(row);
    foreach(var item in blocked.OrderByDescending(x=>x.Value))blocks.Add(new GridRow(name+"|"+item.Key,Names.Label(name),item.Key,item.Value).Tint(0,Theme.Text3));summary.Add(Names.Label(name)+": "+stages[8]+" elegíveis de "+stages[0]);for(int i=0;i<9;i++)total[i]+=stages[i];
   });
   funnelGrid.Sync(rows);funnelBlocks.Sync(blocks);funnelSummary.Text=string.Join("   ",summary);
   var list=new List<PipeStage>();for(int i=0;i<9;i++)list.Add(new PipeStage{Name=StageNames[i],Count=total[i],Reasons=stopped[i].OrderByDescending(x=>x.Value).ToList(),Note=i==0?"tokens avaliados":i==8?"elegíveis agora":null});
   list.Add(new PipeStage{Name="Observação",Count=watches.Count,Waiting=true,Note="confirmam cotação"});list.Add(new PipeStage{Name="Fila",Count=queues.Count,Waiting=true,Note="aguardam preço novo"});list.Add(new PipeStage{Name="Posições",Count=names.Sum(n=>books[n].Positions.Count),Waiting=true,Note="abertas neste modo"});
   pipeline.Set("Fluxo de decisão",names.Length>1?"Soma de "+names.Length+" perfis, cada um avalia todos os tokens":"Cada etapa só recebe quem passou na anterior",list);
  }
  void RenderAgent(){using(ui.Step("Agente"))RenderAgentNow();}
  void RenderAgentNow(){
   if(agentFigures==null||!Showing("Agente")||agentPages.Index!=0)return;RenderAgentState();
   var names=ActiveBookNames();var today=names.SelectMany(n=>books[n].History).Where(h=>h.Time.ToLocalTime().Date==DateTime.Now.Date).ToArray();int bought=today.Count(h=>h.Side=="Compra virtual"),sold=today.Length-bought,down=shell.Sources.Count(s=>s.State==SourceState.Down||s.State==SourceState.Limited);
   var f=CurrentFunnel(false);if(f==null)return;Func<string,FunnelGroup,string> tip=(text,g)=>text+"\n"+string.Join("\n",FunnelClass.All.Where(c=>c.Group==g&&f.Count(c.Key)>0).Select(c=>c.Name+": "+f.Count(c.Key)));
   agentFigures.Set(new Figure("Analisados",tokens.Count.ToString(),null,f.Tradable+" negociáveis","Tokens no radar. Negociáveis são os que têm pool onde a simulação é possível."),new Figure("Auditados",tokens.Values.Count(t=>t.RecentSecurity).ToString(),null,"GoPlus"),new Figure("Só pesquisa",f.Count(FunnelGroup.Research).ToString(),null,"sem pool negociável",tip("Curvas e pools em que não se simula compra.",FunnelGroup.Research)),new Figure("Sem dados",f.Count(FunnelGroup.Data).ToString(),null,"insuficientes",tip("Falta um dado de mercado obrigatório.",FunnelGroup.Data)),new Figure("Auditoria",f.Count(FunnelGroup.Audit).ToString(),null,"incompleta",tip("Falta a resposta de uma fonte de segurança.",FunnelGroup.Audit)),new Figure("Reprovados",(f.Count(FunnelGroup.Market)+f.Count(FunnelGroup.Contract)).ToString(),null,f.Count(FunnelGroup.Contract)+" no contrato",tip(tip("Uma regra respondeu não.",FunnelGroup.Market),FunnelGroup.Contract)),new Figure("Elegíveis",f.Count("elegivel").ToString()),new Figure("Observação",watches.Count.ToString()),new Figure("Fila",queues.Count.ToString()),new Figure("Compras hoje",bought.ToString(),null,"simuladas"),new Figure("Vendas hoje",sold.ToString(),null,"simuladas"),new Figure("Fontes fora",down.ToString(),down>0?Theme.Red:(Color?)null,"de "+shell.Sources.Count));
  }
  void RenderAgentState(){
   if(statePanel==null)return;var now=DateTime.UtcNow;string next=!autoScan.Checked?"scanner pausado":scanRunning?"em andamento":cycleStarted==DateTime.MinValue?"em instantes":"em "+Math.Max(0,30-(int)((now-cycleStarted).TotalSeconds)%30)+" s";
   statePanel.Set(shell.Agent,riskStops,Names.Label(ChosenMode())+(EngineLab.Any?"   Motor experimental":"")+"   Sessão "+Fmt.Span(now-sessionStarted)+"   Ciclos "+completedCycles+"   Último "+(lastSuccessfulCycle==DateTime.MinValue?"nenhum":Fmt.Ago(lastSuccessfulCycle))+"   Próximo "+next+(cycleGap>45?"   Intervalo anterior "+Math.Round(cycleGap)+" s":""));
   bool on=autoPaper.Checked;startButton.Set(on?"Pausar agente":"Iniciar Auto Paper",on?Tone.Quiet:Tone.Gold,on?"pause":"play");
   if(agentPages.Index==0){timeline.Invalidate();RenderRisk();}
  }
  // The same sums as RiskStop and DailyHalt. With several wallets, each line shows the one closest to its limit.
  void RenderRisk(){
   var names=ActiveBookNames();var worst=new Gauge[4];Action<int,string,string,string,double?,string> put=(i,name,label,text,percent,help)=>{if(worst[i]!=null&&worst[i].Percent.HasValue&&(!percent.HasValue?false:percent<=worst[i].Percent))return;if(worst[i]!=null&&!percent.HasValue)return;worst[i]=new Gauge{Name=label,Text=text+(names.Length>1?"  "+Names.Label(name):""),Percent=percent,Tip=()=>new Tip(label,help).Row("Carteira",Names.Label(name)).Row("Em uso",text)};};
   foreach(var n in names)ViewBook(n,()=>{
    double value=book.Cash,cost=0;bool known=true;foreach(var p in book.Positions){var mark=RiskValue(p);if(!mark.HasValue){known=false;continue;}value+=mark.Value;cost+=Math.Max(p.Cost,mark.Value);}
    double max=(double)exposure.Value,dd=(double)ddLimit.Value,day=(double)dailyLoss.Value,streakMax=(double)lossStreak.Value,peak=Math.Max(book.HighWater,book.Cash+book.Positions.Sum(p=>p.Cost)),fall=peak>0?Math.Max(0,(1-value/peak)*100):0;
    var today=book.History.Where(h=>h.Time.ToLocalTime().Date==DateTime.Now.Date).ToArray();double lost=Math.Max(0,-(today.Sum(h=>h.Pnl??0)+OpenLoss()));int streak=today.Reverse().Where(h=>h.OutcomePnl.HasValue).TakeWhile(h=>h.OutcomePnl.Value<0).Count();
    put(0,n,"Exposição",known?Fmt.Money(cost)+" de "+Fmt.Money(max):Fmt.None,known&&max>0?cost/max*100:(double?)null,"Maior valor entre o custo e a saída estimada das posições abertas. A próxima entrada também precisa caber.");
    put(1,n,"Drawdown",known?Fmt.Pct(fall)+" de "+Fmt.Pct(dd):Fmt.None,known&&dd>0?fall/dd*100:(double?)null,"Queda desde o pico de patrimônio registrado.");
    put(2,n,"Perda do dia",known?Fmt.Money(lost)+" de "+Fmt.Money(day):Fmt.None,known&&day>0?lost/day*100:(double?)null,"Resultado realizado hoje mais as perdas abertas.");
    put(3,n,"Perdas seguidas",streak+" de "+streakMax,streakMax>0?streak/streakMax*100:(double?)null,"Perdas seguidas hoje, sem ganho entre elas.");
   });
   riskPanel.Set(riskStops.Count>0?"entradas bloqueadas":"entradas liberadas",worst);
  }
 }
 static class ControlExtensions {public static T Also<T>(this T c,Action<T> change)where T:Control{change(c);return c;}}
}
