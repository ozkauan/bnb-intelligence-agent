using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // ---- Diagnostics
  Sections diagnosticPages;Label diagSummary;FigureStrip sourceFigures;
  Control BuildDiagnostics(){
   sourceGrid=G("Fonte","Consultas","Respondeu","Resposta útil","Média","Mediana","P95","Parciais","Vazias","Sem conteúdo","Erros HTTP","Sem resposta","Do cache","Evitadas","Tokens vencidos","Última válida").Widths(90,62,68,78,66,66,66,55,50,75,65,75,60,60,85,75).Right(1,2,3,4,5,6,7,8,9,10,11,12,13,14);
   apiGrid=G("Fonte","Endpoint","Consultas","Falhas","429","Vazias","Média","Última","Último estado").Widths(130,190,65,55,45,55,60,60,170).Right(2,3,4,5,6,7);apiGrid.Empty="Nenhuma consulta nesta sessão.";diagReasons=G("Motivo registrado no último ciclo","Tokens e perfis").Widths(320,70).Right(1);diagReasons.Empty="Nenhuma avaliação neste ciclo.";
   logs=R();diagSummary=L("");exportDiagnosticButton=B("Exportar diagnóstico completo (.zip)",async delegate{await ExportDiagnostics();},Tone.Primary,"download");sourceFigures=new FigureStrip(150);
   var telemetry=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=Theme.Pad(14,8,14,8),BackColor=Theme.Panel};Theme.DarkScroll(telemetry);foreach(var x in new[]{status,auditState,monitorState,regimeLabel}){x.AutoSize=true;x.ForeColor=Theme.Text2;x.Font=Theme.Ui(13);x.Margin=Theme.Pad(0,2,0,14);x.MaximumSize=new Size(Theme.S(900),0);}
   foreach(var x in new[]{new{T="Scanner",C=status},new{T="Auditorias",C=auditState},new{T="Monitor de posições",C=monitorState},new{T="Mercado no radar",C=regimeLabel}}){var h=Heading(x.T);h.Margin=Theme.Pad(0,4,0,0);telemetry.Controls.Add(h);telemetry.Controls.Add(x.C);}
   diagnosticPages=new Sections(new[]{"Fontes","Bloqueios","Telemetria","Registros","Estabilidade","Automáticos","Histórico","Prontidão"},Stack(new Deck(true,8).Add(Frame(sourceGrid),1,150).Add(Frame(apiGrid),1.3,140),sourceFigures),Frame(diagReasons),Frame(telemetry),Frame(logs,8),BuildStability(),BuildAuto(),BuildHistory(),BuildReady());diagnosticPages.Changed=i=>RenderDiagnostics();return Stack(diagnosticPages,Strip(new Control[]{exportDiagnosticButton}.Concat(NewsControls()).Concat(new Control[]{B("Atualizar",RenderDiagnostics,Tone.Quiet,"refresh-cw"),diagSummary}).ToArray()));
  }
  void RenderDiagnostics(){
   if(apiGrid==null||diagReasons==null||!Showing("Diagnósticos"))return;
   sourceFigures.Set(Sources().Select(s=>new Figure(s.Name,SourceStatus.Label(s.State),SourceStatus.Tint(s.State),s.Seen==DateTime.MinValue?"sem consulta":Fmt.Ago(s.Seen)+(s.Latency.HasValue?", "+s.Latency.Value.ToString("0")+" ms":""),s.Detail)).ToArray());
   RenderNews();if(diagnosticPages.Index==7)RenderReady();else if(diagnosticPages.Index==6)RenderJournal();else if(diagnosticPages.Index==5)RenderAuto();else if(diagnosticPages.Index==4)RenderStability();else if(diagnosticPages.Index==0)RenderSourceHealth();
   apiGrid.Sync(DiagnosticsLog.ApiRows().Select(h=>new GridRow(h.Provider+h.Endpoint,h.Provider,h.Endpoint,h.Calls,h.Failures,h.Limited,h.Empty,h.Http>0?Math.Round(h.TotalMs/h.Http)+" ms":"sem HTTP",h.LastMs>0?Math.Round(h.LastMs)+" ms":"sem HTTP",Names.Human(h.LastStatus)+", "+h.Last.ToLocalTime().ToString("HH:mm:ss")).Tint(3,h.Failures>0?Theme.Amber:Theme.Text2).Tint(4,h.Limited>0?Theme.Amber:Theme.Text2)).ToArray());
   diagReasons.Sync(groups.Values.SelectMany(x=>x.Reasons.Values).GroupBy(x=>x).OrderByDescending(x=>x.Count()).Take(60).Select(g=>new GridRow(g.Key,Names.Human(PlainReason(g.Key)),g.Count())).ToArray());
   diagSummary.Text="Registros locais: "+Names.Human(DiagnosticsLog.State)+"   Ciclos "+completedCycles+(delayedCycles+missedCycles>0?" ("+delayedCycles+" atrasados, "+missedCycles+" inícios adiados)":"")+"   Sessão "+Fmt.Span(DateTime.UtcNow-sessionStarted)+"   Paper mode"+(newsIssue==null?"":"   "+newsIssue);
  }

  // ---- Settings of the interface. Nothing here changes a rule of the agent.
  Control BuildSettings(){
   Func<string,string,Control[],Control> block=(title,note,items)=>{
    var box=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,BackColor=Theme.Panel,Padding=Theme.Pad(16,10,16,12),Margin=Theme.Pad(0,0,12,12),MinimumSize=new Size(Theme.S(372),0)};var h=Heading(title);h.Margin=Theme.Pad(0,2,0,2);box.Controls.Add(h);var n=L(note);n.MaximumSize=new Size(Theme.S(340),0);n.Margin=Theme.Pad(0,0,0,10);box.Controls.Add(n);foreach(var c in items){c.Margin=Theme.Pad(0,0,0,8);box.Controls.Add(c);}return box;};
   var page1=new FlowLayoutPanel{WrapContents=true,AutoScroll=true,Padding=Theme.Pad(0,12,0,0),BackColor=Theme.Bg};Theme.DarkScroll(page1);
   var density=Choice("Compacto","Normal","Expandido");density.SelectedItem=Prefs.Density;density.SelectedIndexChanged+=delegate{Prefs.Density=Convert.ToString(density.SelectedItem);SavePrefs();PulseMode();};
   page1.Controls.Add(block("Listas de tokens","Aparência e comportamento das listas do Pulse e do Descobrir.",new Control[]{new Picker(density,220,"Tamanho dos cards"),PrefToggle("Congelar a ordem com o mouse sobre a lista",()=>Prefs.HoverFreeze,on=>Prefs.HoverFreeze=on),PrefToggle("Mostrar tokens ocultos",()=>Prefs.ShowIgnored,on=>{Prefs.ShowIgnored=on;PulseMode();}),PrefToggle("Baixar imagens dos tokens (DEX Screener)",()=>Prefs.Images,on=>{Prefs.Images=on;images.Enabled=on;}),B("Métricas dos cards",()=>EditMetrics(),Tone.Quiet,"sliders-horizontal"),B("Limpar favoritos, acompanhados e ocultos",delegate{if(!Confirm("Limpar as três listas? Isso não afeta o agente nem as carteiras.","Listas pessoais","Limpar"))return;Prefs.Favorites.Clear();Prefs.Follow.Clear();Prefs.Ignored.Clear();SavePrefs();PulseMode();RenderTokens();},Tone.Quiet,"trash-2")}));
   page1.Controls.Add(block("Movimento e layout","As preferências ficam em um arquivo próprio, separado das configurações do agente.",new Control[]{PrefToggle("Animações e destaque de mudança de preço",()=>Prefs.Animations,on=>{Prefs.Animations=on;Theme.Animations=on;}),PrefToggle("Painel lateral do token",()=>Prefs.InspectorOpen,ToggleInspector),B("Restaurar a aparência padrão",delegate{if(!Confirm("Restaurar colunas, métricas, filtros e presets? Favoritos, agente e carteiras continuam iguais.","Aparência padrão","Restaurar"))return;RestoreLook();density.SelectedItem=Prefs.Density;},Tone.Quiet,"rotate-ccw")}));
   page1.Controls.Add(block("Dados e atualizações","Carteiras, histórico e capturas ficam só neste computador.",new Control[]{StudyOption(),B("Abrir pasta de dados",delegate{Directory.CreateDirectory(folder);using(Process.Start("explorer.exe",folder)){}},Tone.Quiet,"folder"),B("Ver atualizações",ShowUpdates,Tone.Quiet,"download"),UpdaterButton(),B("Documentação do DEX Screener",()=>OpenLink("https://docs.dexscreener.com/api/reference"),Tone.Quiet,"external-link"),B("Documentação da Axiom",()=>OpenLink("https://axiom.trade/docs/axiom/finding-tokens/pulse"),Tone.Quiet,"external-link")}));
   page1.Controls.Add(block("Agente","Regras, limites e custos ficam na tela Agente. Esta tela nunca muda uma regra.",new Control[]{B("Limites e custos",()=>Go("Agente",2),Tone.Quiet,"sliders-horizontal"),B("Limites por perfil",ConfigureProfiles,Tone.Quiet,"user-round-cog"),B("Prazos por setup",EditDurations,Tone.Quiet,"clock")}));
   page1.Controls.Add(block("Estudos de segurança e dados","Só observam. O que consulta a rede vem desligado, e nada aqui compra, vende ou muda uma regra.",StudySwitches(false)));page1.Controls.Add(block("Experimentos","Rodada P1. Tudo vem desligado. Ligue um por vez e acompanhe em Laboratório, Experimentos.",StudySwitches(true)));StartChainStudies();
   var keys=G("Atalho","Ação").Widths(60,240);foreach(var k in new[]{"Ctrl+K|Buscar token, contrato, pool ou tela","Ctrl+F|Filtrar a lista da tela atual","Ctrl+1|Pulse","Ctrl+2|Portfólio","Ctrl+3|Agente","Ctrl+4|Laboratório","Setas e Enter|Percorrer a lista e abrir o token selecionado","Esc|Fechar menu, reduzir o gráfico ou recolher o painel","F12|Parada de emergência: desliga scanner, compras e monitor de saídas"})keys.Rows.Add(k.Split('|'));
   return new Sections(new[]{"Interface","Atalhos"},page1,Stack(Frame(keys),Strip(L("Nenhum atalho compra ou vende. Toda ordem manual exige a tese e o botão Simular compra."))));
  }
  Toggle PrefToggle(string text,Func<bool> read,Action<bool> write){var box=Option(read());box.CheckedChanged+=delegate{if(box.Checked!=read())write(box.Checked);SavePrefs();RenderTokens();};prefSync.Add(()=>box.Checked=read());return new Toggle(text,box);}
  readonly List<Action> prefSync=new List<Action>();
  void RestoreLook(){
   var d=new UiPrefs();Prefs.Density=d.Density;Prefs.Animations=Theme.Animations=true;Prefs.HoverFreeze=Prefs.Images=true;images.Enabled=true;Prefs.TableMode=Prefs.ShowIgnored=false;Prefs.Metrics=d.Metrics;Prefs.TableColumns=d.TableColumns;Prefs.Presets=d.Presets;Prefs.InspectorWidth=d.InspectorWidth;Prefs.ColumnWeights=null;pulseDeck.Weights=new double[]{1,1,1};work.Resize(inspector,d.InspectorWidth);
   for(int i=0;i<pulseColumns.Count;i++){var s=pulseColumns[i].Settings;s.View=d.Columns[i].View;s.Sort=d.Columns[i].Sort;s.Ascending=false;s.Preset="Todos";s.Filter=new VisualFilter();s.Hidden=false;pulseDeck.Show(pulseColumns[i],true);}Prefs.Radar.Sort=d.Radar.Sort;Prefs.Radar.Ascending=false;ToggleInspector(true);foreach(var x in prefSync)x();PulseMode();SavePrefs();RenderTokens();
  }
 }
}
