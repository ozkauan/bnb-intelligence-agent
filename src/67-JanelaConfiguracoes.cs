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
  // The five sources, the header and the bar at the bottom: none of them is ever out of sight, least of all one that fails.
  const int SourcesHeight=6*36+20;
  Control BuildDiagnostics(){
   sourceGrid=G("Fonte","Estado","Consultas","Respondeu","Resposta útil","Média","Mediana","P95","Parciais","Vazias","Sem conteúdo","Erros HTTP","Sem resposta","Do cache","Evitadas","Tokens vencidos","Última válida").Widths(122,116,72,78,88,68,70,68,58,50,84,72,82,64,62,96,86).Names(122,106).Right(2,3,4,5,6,7,8,9,10,11,12,13,14,15);
   apiGrid=G("Fonte","Endpoint","Consultas","Falhas","429","Vazias","Média","Última","Último estado").Widths(130,190,65,55,45,55,60,60,170).Right(2,3,4,5,6,7);apiGrid.Empty="Nenhuma consulta nesta sessão.";diagReasons=G("Motivo registrado no último ciclo","Tokens e perfis").Widths(320,70).Right(1);diagReasons.Empty="Nenhuma avaliação neste ciclo.";
   logs=R();diagSummary=Note("");exportDiagnosticButton=B("Exportar diagnóstico completo (.zip)",async delegate{await ExportDiagnostics();},Tone.Primary,"download");sourceFigures=new FigureStrip(150){Lead=1,First=20,Rule=false};
   var telemetry=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=Theme.Pad(14,8,14,8),BackColor=Theme.Panel};Theme.DarkScroll(telemetry);foreach(var x in new[]{status,auditState,monitorState,regimeLabel}){x.AutoSize=true;x.ForeColor=Theme.Text2;x.Font=Theme.Ui(13);x.Margin=Theme.Pad(0,2,0,14);x.MaximumSize=new Size(Theme.S(900),0);}
   foreach(var x in new[]{new{T="Scanner",C=status},new{T="Auditorias",C=auditState},new{T="Monitor de posições",C=monitorState},new{T="Mercado no radar",C=regimeLabel}}){var h=Heading(x.T);h.Margin=Theme.Pad(0,4,0,0);telemetry.Controls.Add(h);telemetry.Controls.Add(x.C);}
   diagnosticPages=new Sections(new[]{"Fontes","Bloqueios","Telemetria","Registros","Estabilidade","Automáticos","Histórico","Prontidão"},new ScrollPage(new Deck(true,8).AddFixed(new WidePage(sourceGrid,1430),SourcesHeight,120).Add(Stack(new WidePage(apiGrid,1000),Strip(Heading("Por endereço consultado"))),1,180),SourcesHeight+188),Frame(diagReasons),Frame(telemetry),Frame(logs,8),BuildStability(),BuildAuto(),BuildHistory(),BuildReady());diagnosticPages.Changed=i=>{sourceFigures.Visible=i<4||i==5;RenderDiagnostics();};
   // Stability, History and Readiness open with numbers of their own, so the strip above the tabs leaves them its place.
   var news=NewsControls();
   var line=Page("Diagnósticos",new Control[]{new Picker(newsFrom,250,"Período"),diagSummary},new Control[]{news[1],news[3],B("",RenderDiagnostics,Tone.Quiet,"refresh-cw").Also(b=>{b.AccessibleName="Atualizar";tips.SetToolTip(b,"Atualizar esta tela");}),news[0],exportDiagnosticButton});
   // In a narrow window the two secondary commands keep only the icon, so the bar stays in one line and the tables keep their height.
   var small=new[]{new{B=(ActionButton)news[1],T=news[1].Text,I=((ActionButton)news[1]).Icon},new{B=(ActionButton)news[3],T=news[3].Text,I="more-vertical"}};var wide=((ActionButton)news[3]).Icon;foreach(var x in small)tips.SetToolTip(x.B,x.T);
   line.SizeChanged+=delegate{bool tight=line.Width<Theme.S(1240);foreach(var x in small){string text=tight?"":x.T;if(x.B.Text==text)continue;x.B.Set(text,x.B.Tone,tight||x.B==news[1]?x.I:wide,x.B.Enabled);x.B.AccessibleName=x.T;x.B.Fit();}};
   return Stack(diagnosticPages,line,sourceFigures);
  }
  void RenderDiagnostics(){
   if(apiGrid==null||diagReasons==null||!Showing("Diagnósticos"))return;
   DiagnosticFigures();
   RenderNews();if(diagnosticPages.Index==7)RenderReady();else if(diagnosticPages.Index==6)RenderJournal();else if(diagnosticPages.Index==5)RenderAuto();else if(diagnosticPages.Index==4)RenderStability();else if(diagnosticPages.Index==0)RenderSourceHealth();
   apiGrid.Sync(DiagnosticsLog.ApiRows().Select(h=>new GridRow(h.Provider+h.Endpoint,h.Provider,h.Endpoint,h.Calls,h.Failures,h.Limited,h.Empty,h.Http>0?Math.Round(h.TotalMs/h.Http)+" ms":"sem HTTP",h.LastMs>0?Math.Round(h.LastMs)+" ms":"sem HTTP",Names.Human(h.LastStatus)+", "+h.Last.ToLocalTime().ToString("HH:mm:ss")).Tint(3,h.Failures>0?Theme.Amber:Theme.Text2).Tint(4,h.Limited>0?Theme.Amber:Theme.Text2)).ToArray());
   diagReasons.Sync(groups.Values.SelectMany(x=>x.Reasons.Values).GroupBy(x=>x).OrderByDescending(x=>x.Count()).Take(60).Select(g=>new GridRow(g.Key,Names.Human(PlainReason(g.Key)),g.Count())).ToArray());
   diagSummary.Text=newsIssue??"";
  }

  // What matters first about the sources, the time of validation and the session. The state of each source is in the table, and in the bar at the bottom.
  void DiagnosticFigures(){
   var sources=Sources();var rows=DiagnosticsLog.ApiRows();int good=sources.Count(s=>s.State==SourceState.Ok);var bad=sources.Where(s=>s.State!=SourceState.Ok).ToArray();var failed=rows.Where(r=>r.Failures>0&&r.Last>r.LastValid).OrderByDescending(r=>r.Last).FirstOrDefault();var valid=rows.Where(r=>r.LastValid!=DateTime.MinValue).OrderByDescending(r=>r.LastValid).FirstOrDefault();
   Func<ApiHealthRow,string> who=r=>{var h=Hosts.FirstOrDefault(x=>FromHost(r,x));return h==null?r.Provider:h[0];};var run=stability.Current;string late=delayedCycles+missedCycles>0?delayedCycles+" atrasados, "+missedCycles+" inícios adiados":"nenhum atrasado";string logsNow=Names.Human(DiagnosticsLog.State);
   sourceFigures.Set(new Figure("Saúde agora",good+" de "+sources.Count+" fontes",null,"operacionais",bad.Length==0?"Todas as fontes responderam há pouco.":string.Join(". ",bad.Select(s=>s.Name+": "+SourceStatus.Label(s.State)))+"."),
    failed==null?new Figure("Última falha de fonte","nenhuma em aberto",null,rows.Sum(r=>r.Failures)+" falhas na sessão","Nenhum endereço está com a última resposta inválida."):new Figure("Última falha de fonte",who(failed),Theme.Amber,Names.Human(failed.LastStatus)+", "+failed.Last.ToLocalTime().ToString("HH:mm:ss"),"Endereço cuja última resposta não foi válida: "+failed.Provider+failed.Endpoint+"."),
    new Figure("Última leitura válida",valid==null?"nenhuma":valid.LastValid.ToLocalTime().ToString("HH:mm:ss"),null,valid==null?"nesta sessão":who(valid)),
    new Figure("Estabilidade seguida",stability.Complete?"72 h concluídas":run==null?"parada":Fmt.Span(run.Length),stability.Complete?Theme.Green:run==null?Theme.Amber:(Color?)null,stability.Complete||run!=null?"meta de 72 h":stability.Waiting??"aguardando coleta","O detalhe está na aba Estabilidade."),
    new Figure("Sessão",completedCycles+(completedCycles==1?" ciclo":" ciclos"),null,late,"Aberta há "+Fmt.Span(DateTime.UtcNow-sessionStarted)+", em Paper Mode."),new Figure("Registros locais",logsNow,null,DiagnosticsLog.UsedMb.ToString("0",System.Globalization.CultureInfo.InvariantCulture)+" MB usados",logsNow));
  }

  // ---- Settings of the interface. Nothing here changes a rule of the agent.
  SettingsPage settingsPage;
  Control BuildSettings(){
   var density=Choice("Compacto","Normal","Expandido");density.SelectedItem=Prefs.Density;var sizes=new[]{"Compacto","Normal","Expandido"}.Select(name=>B(name,()=>density.SelectedItem=name)).ToArray();Action mark=()=>{foreach(var b in sizes){b.On=b.Text==Prefs.Density;b.Invalidate();}};mark();density.SelectedIndexChanged+=delegate{Prefs.Density=Convert.ToString(density.SelectedItem);SavePrefs();PulseMode();mark();};
   Func<int,string,string,string> many=(n,one,more)=>n==0?"nenhum "+one:n+" "+(n==1?one:more);
   Func<string,string,Func<bool>,Action<bool>,SettingRow> option=(text,explain,read,write)=>new SettingRow(text,explain,PrefToggle(text,read,write));
   var lists=new SettingGroup("Listas de tokens","",new SettingRow("Tamanho dos cartões","Vale para o Pulse e o Scanner",new SegmentBar(sizes)),option("Congelar a ordem com o mouse sobre a lista","Nenhuma ação muda de alvo enquanto você aponta",()=>Prefs.HoverFreeze,on=>Prefs.HoverFreeze=on),
    new SettingRow("Mostrar tokens ocultos",()=>{int n=Prefs.Ignored.Count;return n==0?"Nenhum oculto agora":n+(n==1?" oculto agora":" ocultos agora");},PrefToggle("Mostrar tokens ocultos",()=>Prefs.ShowIgnored,on=>{Prefs.ShowIgnored=on;PulseMode();})),
    option("Baixar imagens dos tokens","Do DEX Screener. Desligado, aparecem as iniciais",()=>Prefs.Images,on=>{Prefs.Images=on;images.Enabled=on;}),new SettingRow("Métricas dos cartões",()=>Prefs.Metrics.Count+" visíveis",B("Escolher",()=>EditMetrics(),Tone.Quiet,"sliders-horizontal")),
    new SettingRow("Favoritos, acompanhados e ocultos",()=>many(Prefs.Favorites.Count,"favorito","favoritos")+", "+many(Prefs.Follow.Count,"acompanhado","acompanhados")+", "+many(Prefs.Ignored.Count,"oculto","ocultos"),B("Limpar",delegate{if(!Confirm("Limpar as três listas? Isso não afeta o agente nem as carteiras.","Listas pessoais","Limpar"))return;Prefs.Favorites.Clear();Prefs.Follow.Clear();Prefs.Ignored.Clear();SavePrefs();PulseMode();RenderTokens();settingsPage.Refresh();},Tone.Quiet,"trash-2")));
   var motion=new SettingGroup("Movimento e layout","Guardados em um arquivo próprio, separado das configurações do agente.",option("Animações e destaque de mudança de preço","",()=>Prefs.Animations,on=>{Prefs.Animations=on;Theme.Animations=on;}),option("Painel lateral do token","Ao lado das listas. Em janela com menos de 1.500 px, abre por cima ao escolher um token. Esc recolhe",()=>Prefs.InspectorOpen,PanelPreference),
    new SettingRow("Aparência padrão","Restaura colunas, métricas, filtros e presets",B("Restaurar",delegate{if(!Confirm("Restaurar colunas, métricas, filtros e presets? Favoritos, agente e carteiras continuam iguais.","Aparência padrão","Restaurar"))return;RestoreLook();density.SelectedItem=Prefs.Density;},Tone.Quiet,"rotate-ccw")));
   var updater=(ActionButton)UpdaterButton();updater.Text="Conferir";updater.Fit();
   var data=new SettingGroup("Dados e atualizações","Carteiras, histórico e capturas ficam só neste computador.",new SettingRow("Estudo das saídas","Só mede, não vende",StudyOption()),new SettingRow("Pasta de dados","",B("Abrir",delegate{Directory.CreateDirectory(folder);using(Process.Start("explorer.exe",folder)){}},Tone.Quiet,"folder")),
    new SettingRow("Atualizações",ObservationResearch.CurrentEngine+", build "+BuildNumber,B("Ver",ShowUpdates,Tone.Quiet,"download")),new SettingRow("Atualizador","Confere se ele aceita versões maiores. A troca pede confirmação",updater),
    new SettingRow("Documentação das fontes","DEX Screener e Axiom",B("DEX Screener",()=>OpenLink("https://docs.dexscreener.com/api/reference"),Tone.Quiet,"external-link"),B("Axiom",()=>OpenLink("https://axiom.trade/docs/axiom/finding-tokens/pulse"),Tone.Quiet,"external-link")));
   var agent=new SettingGroup("Agente","Esta tela nunca muda uma regra. Os botões levam às regras do agente.",new SettingRow("Limites e custos","",B("Abrir",()=>Go("Agente",2),Tone.Quiet,"sliders-horizontal")),new SettingRow("Limites por perfil","",B("Ver",ConfigureProfiles,Tone.Quiet,"user-round-cog")),new SettingRow("Prazos por setup","",B("Ver",EditDurations,Tone.Quiet,"clock")));
   Func<string,SettingRow[]> studies=round=>{var notes=Studies.Round(round).Select(s=>s.Note+(s.Asks?" Consulta a rede.":"")).ToArray();return StudySwitches(round).Select((c,i)=>new SettingRow(c.Text,notes[i],c)).ToArray();};
   var study=new SettingGroup("Estudos de segurança e dados","Só observam. O que consulta a rede vem desligado, e nada aqui compra, vende ou muda uma regra.",studies(""));var trials=new SettingGroup("Experimentos","Rodada P1. Tudo vem desligado. Ligue um por vez e acompanhe em Laboratório, Experimentos.",studies("P1"));var networks=new SettingGroup("Solana e Ethereum em Paper Mode","Sempre simulado, com carteira e regras próprias. A BNB Chain continua na tela Agente.",studies("P2"));StartChainStudies();
   settingsPage=new SettingsPage(new[]{lists,motion},new[]{data,agent},new[]{networks,study,trials});
   var keys=G("Atalho","Ação").Widths(60,240);foreach(var k in new[]{"Ctrl+K|Buscar token, contrato, pool ou tela","Ctrl+F|Filtrar a lista da tela atual","Ctrl+1|Pulse","Ctrl+2|Portfólio","Ctrl+3|Agente","Ctrl+4|Laboratório","Setas e Enter|Percorrer a lista e abrir o token selecionado","Ctrl+J|Abrir ou recolher as decisões e posições no pé da janela","Esc|Fechar menu, reduzir o gráfico ou recolher o painel","F12|Parada de emergência: desliga scanner, compras e monitor de saídas"})keys.Rows.Add(k.Split('|'));
   return Stack(new Sections(new[]{"Interface","Atalhos"},settingsPage,Stack(Frame(keys),Strip(L("Nenhum atalho compra ou vende. Toda ordem manual exige a tese e o botão Simular compra.")))),Page("Configurações",new Control[]{Note("Aparência e dados deste PC. As regras do agente ficam na tela Agente.")},null));
  }
  Toggle PrefToggle(string text,Func<bool> read,Action<bool> write){var box=Option(read());box.CheckedChanged+=delegate{if(box.Checked!=read())write(box.Checked);SavePrefs();RenderTokens();};prefSync.Add(()=>box.Checked=read());return new Toggle(text,box);}
  readonly List<Action> prefSync=new List<Action>();
  void RestoreLook(){
   var d=new UiPrefs();Prefs.Density=d.Density;Prefs.Animations=Theme.Animations=true;Prefs.HoverFreeze=Prefs.Images=true;images.Enabled=true;Prefs.TableMode=Prefs.ShowIgnored=false;Prefs.Metrics=d.Metrics;Prefs.TableColumns=d.TableColumns;Prefs.Presets=d.Presets;Prefs.InspectorWidth=d.InspectorWidth;Prefs.ColumnWeights=null;pulseDeck.Weights=new double[]{1,1,1};work.Resize(inspector,d.InspectorWidth);
   for(int i=0;i<pulseColumns.Count;i++){var s=pulseColumns[i].Settings;s.View=d.Columns[i].View;s.Sort=d.Columns[i].Sort;s.Ascending=false;s.Preset="Todos";s.Filter=new VisualFilter();s.Hidden=false;pulseDeck.Show(pulseColumns[i],true);}Prefs.Radar.Sort=d.Radar.Sort;Prefs.Radar.Ascending=false;ToggleInspector(true);foreach(var x in prefSync)x();PulseMode();SavePrefs();RenderTokens();
  }
 }
}
