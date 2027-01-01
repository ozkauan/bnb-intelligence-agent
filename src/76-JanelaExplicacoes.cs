using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // The screens that explain the numbers: funnel of the cycle, origin of the data, costs and results of a wallet. They only read.
 public partial class MainForm {
  internal static Color MoodTint(Mood m){return m==Mood.Good?Theme.Green:m==Mood.Warn?Theme.Amber:m==Mood.Bad?Theme.Red:Theme.Text3;}
  static Color StateTint(EvidenceState s){return s==EvidenceState.Verified?Theme.Green:s==EvidenceState.Reported?Theme.Text:s==EvidenceState.Divergent||s==EvidenceState.Invalid?Theme.Red:s==EvidenceState.Stale||s==EvidenceState.Doubtful?Theme.Amber:Theme.Text3;}
  static Color GroupTint(FunnelGroup g){return g==FunnelGroup.Approved?Theme.Green:g==FunnelGroup.Ongoing?Theme.Blue:g==FunnelGroup.Market||g==FunnelGroup.Contract||g==FunnelGroup.Wallet?Theme.Text:g==FunnelGroup.Research?Theme.Text3:Theme.Amber;}

  // ---- Funnel of the cycle: every token in exactly one class.
  Grid classGrid,classTokens;FigureStrip funnelFigures;ComboBox funnelWallet,funnelMoment;Label funnelNote,funnelTitle;string funnelKey;Funnel agentFunnel,shownFunnel;DateTime agentFunnelAt;bool funnelFilling;
  Control BuildCycleFunnel(){
   funnelFigures=new FigureStrip(118);classGrid=G("Etapa","Classe","Tokens","%").Widths(110,140,50,45).Right(2,3);classGrid.Empty="Nenhum token avaliado ainda.";classTokens=G("Token","Classe","Primeira regra que parou","O que definiu a classe","Outros bloqueios já conhecidos","Leitura de holders").Widths(70,95,180,180,190,110);classTokens.Empty="Nenhum token nesta classe agora.";
   funnelWallet=Choice(ActiveBookNames());if(funnelWallet.Items.Count>0)funnelWallet.SelectedIndex=0;funnelWallet.SelectedIndexChanged+=delegate{if(!funnelFilling)RenderCycleFunnel(true);};funnelMoment=Choice(new[]{"Fechamento do ciclo","Agora, ao vivo"});funnelMoment.SelectedIndex=0;funnelMoment.SelectedIndexChanged+=delegate{RenderCycleFunnel(true);};funnelNote=L("");funnelTitle=L("");
   classGrid.SelectionChanged+=delegate{if(funnelFilling||classGrid.SelectedRows.Count==0)return;if(!classGrid.Focused){funnelFilling=true;classGrid.Mark(funnelKey);funnelFilling=false;return;}string key=classGrid.SelectedRows[0].Tag as string;if(key==null||key==funnelKey)return;funnelKey=key;FillClassTokens();};
   classTokens.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex>=0)OpenAddress(classTokens.Rows[e.RowIndex].Tag as string);};
   var body=new Deck(false,8);body.Add(Frame(classGrid),1,300).Add(Frame(classTokens),2.1,420);
   return Stack(body,Strip(new Picker(funnelWallet,210,"Carteira"),new Picker(funnelMoment,230,"Momento"),B("Mostrar todos",()=>{funnelKey=null;funnelFilling=true;classGrid.ClearSelection();funnelFilling=false;FillClassTokens();},Tone.Quiet,"list"),B("Atualizar",()=>RenderCycleFunnel(true),Tone.Quiet,"refresh-cw"),funnelTitle),funnelFigures,Strip(funnelNote));
  }
  Funnel CurrentFunnel(bool force){
   var names=ActiveBookNames();if(names.Length==0)return null;
   if(funnelWallet!=null&&!names.SequenceEqual(funnelWallet.Items.Cast<string>())){funnelFilling=true;funnelWallet.Items.Clear();funnelWallet.Items.AddRange(names);funnelWallet.SelectedIndex=0;funnelFilling=false;}
   string wallet=funnelWallet==null?names[0]:Convert.ToString(funnelWallet.SelectedItem);if(force||agentFunnel==null||agentFunnel.Wallet!=wallet||DateTime.UtcNow-agentFunnelAt>TimeSpan.FromSeconds(4)){agentFunnel=BuildFunnel(wallet);agentFunnelAt=DateTime.UtcNow;}return agentFunnel;
  }
  void RenderCycleFunnel(bool force=false){
   if(classGrid==null||strategyMode==null||!Showing("Agente")||agentPages.Index!=1)return;var f=CurrentFunnel(force);if(f==null)return;Funnel closed;bool live=funnelMoment.SelectedIndex==1||!cycleFunnels.TryGetValue(f.Wallet,out closed);if(!live)f=cycleFunnels[f.Wallet];shownFunnel=f;var count=f.Rows.GroupBy(r=>r.Class.Key).ToDictionary(g=>g.Key,g=>g.Count());
   funnelFigures.Set(new[]{new Figure("Avaliados",f.Total.ToString(),null,f.Tradable+" negociáveis","Negociável: pool, preço e liquidez acima de zero, cotação com menos de 2 min e venda possível.")}.Concat(Enum.GetValues(typeof(FunnelGroup)).Cast<FunnelGroup>().Select(g=>{int n=f.Count(g);return new Figure(FunnelClass.Label(g),n.ToString(),n>0?GroupTint(g):Theme.Text3,f.Total>0?Fmt.Pct(100.0*n/f.Total,0):null,string.Join("\n",FunnelClass.All.Where(c=>c.Group==g).Select(c=>c.Name)));})).ToArray());
   funnelFilling=true;classGrid.Sync(FunnelClass.All.Select(c=>{int n;count.TryGetValue(c.Key,out n);var row=new GridRow(c.Key,FunnelClass.Label(c.Group),c.Name,n,f.Total>0?Fmt.Pct(100.0*n/f.Total,0):Fmt.None).Tint(0,Theme.Text3).Tip(1,c.Help).Tip(0,c.Help);var tint=n>0?GroupTint(c.Group):Theme.Text3;return row.Tint(1,n>0?Theme.Text:Theme.Text3).Tint(2,tint).Tint(3,tint);}).ToArray());classGrid.Mark(funnelKey);funnelFilling=false;
   funnelNote.Text=(live?"Ao vivo, calculado às "+f.At.ToLocalTime().ToString("HH:mm:ss")+(funnelMoment.SelectedIndex==0?", porque nenhum ciclo terminou ainda":"")+". ":"Fechamento do ciclo "+f.Cycle+", às "+f.At.ToLocalTime().ToString("HH:mm:ss")+". ")+"Cada token está em uma só classe, e a soma das "+FunnelClass.All.Length+" classes é "+f.Rows.Count+". A classe vem da primeira regra. Se essa regra só esperava um dado e outra já reprovava o token, a classe é a da outra.";FillClassTokens();
  }
  void FillClassTokens(){
   var f=shownFunnel;if(f==null)return;var rows=(funnelKey==null?f.Rows:f.Rows.Where(r=>r.Class.Key==funnelKey)).OrderBy(r=>Array.IndexOf(FunnelClass.All,r.Class)).ThenByDescending(r=>r.Token.Opportunity).ToArray();
   funnelTitle.Text=funnelKey==null?"Todas as classes":FunnelClass.Get(funnelKey).Name+": "+FunnelClass.Get(funnelKey).Help;
   classTokens.Sync(rows.Select(r=>{
    var rest=r.Known.Skip(1).Where(b=>b!=r.Deciding).ToArray();string others=rest.Length==0?"":rest.Length+": "+string.Join("; ",rest.Take(3).Select(b=>b.Shown))+(rest.Length>3?"; …":"");var h=r.Holder??(r.Gate.Group==FunnelGroup.Research||f!=agentFunnel?null:HolderState(r.Token));
    var row=new GridRow(r.Token.Address,r.Token.Symbol??"Sem ticker",r.Class.Name,r.First,r.Why,others,h==null?"Não se aplica":h.Label).Tint(1,GroupTint(r.Class.Group)).Tint(3,r.Deciding==null?Theme.Text3:Theme.Text).Tint(4,Theme.Text2).Tint(5,h==null?Theme.Text3:h.Stage==HolderStage.Done?Theme.Green:h.Stage==HolderStage.Contradictory||h.Stage==HolderStage.Rejected?Theme.Red:Theme.Text2).Tip(1,r.Class.Help).Tip(2,r.First).Tip(3,r.Why);
    if(r.Known.Count>1)row.Tip(4,string.Join("\n",r.Known.Select((b,i)=>(i+1)+". "+Blocker.Label(b.Kind)+": "+b.Shown)));if(h!=null)row.Tip(5,h.Detail);return row;}).ToArray());
  }
  void LogFunnel(){
   foreach(var name in ActiveBookNames()){var f=CloseFunnel(name);var count=f.Rows.GroupBy(r=>r.Class.Key).ToDictionary(g=>g.Key,g=>g.Count());
    DiagnosticsLog.Write("funil","carteira,ciclo,avaliados,negociaveis,"+string.Join(",",FunnelClass.All.Select(c=>c.Key)),new object[]{name,completedCycles,f.Total,f.Tradable}.Concat(FunnelClass.All.Select(c=>{int n;count.TryGetValue(c.Key,out n);return (object)n;})).ToArray());stability.Funnel(f);}
  }

  // ---- Origin of the data: every critical field with its path, and the comparisons between sources.
  Grid traceGrid,pairGrid;Label traceNote;
  Control BuildTrace(){
   traceGrid=G("Grupo","Dado","Valor recebido","Valor usado","Fonte","Coleta","Validade","Bloco","Estado","Observação","Endereço consultado").Widths(60,100,95,80,85,95,50,75,75,190,95);traceGrid.Empty="Escolha um token para ver de onde veio cada dado.";
   pairGrid=G("Comparação","Fonte A","Leitura A","Fonte B","Leitura B","Regra","Resultado").Widths(110,80,80,80,80,170,85);pairGrid.Empty="Escolha um token para comparar as fontes.";traceNote=L("");traceNote.MaximumSize=new Size(Theme.S(1100),0);
   var body=new Deck(true,8);body.Add(Frame(traceGrid),1.6,140).Add(Frame(pairGrid),1,110);return Stack(body,Strip(traceNote));
  }
  void RenderTrace(Token t){
   if(traceGrid==null)return;if(t==null){traceGrid.Sync(new GridRow[0]);pairGrid.Sync(new GridRow[0]);traceNote.Text="";return;}var now=DateTime.UtcNow;
   traceGrid.Sync(DataTrace.Fields(t).Select(f=>new GridRow(f.Key,f.Group,f.Metric,f.Received==null?"não enviado":f.Received.Length==0?"enviado vazio":f.Received,f.Value??Fmt.None,f.Source,f.Seen==DateTime.MinValue?"não consultado":At(f.Seen)+", "+Fmt.Ago(f.Seen),f.Minutes+" min",string.IsNullOrEmpty(f.Block)?"não se aplica":DataTrace.Block(f.Block),FieldEvidence.Label(f.State),Names.Human(f.Reason),Fmt.Short(f.Address))
    .Tint(0,Theme.Text3).Tint(2,f.Received==null?Theme.Text3:Theme.Text2).Tint(4,Theme.Text2).Tint(5,f.Seen!=DateTime.MinValue&&now-f.Seen>TimeSpan.FromMinutes(f.Minutes)?Theme.Amber:Theme.Text2).Tint(6,Theme.Text3).Tint(7,Theme.Text3).Tint(8,StateTint(f.State)).Tint(9,Theme.Text2).Tip(2,f.Received).Tip(9,Names.Human(f.Reason)).Tint(10,Theme.Text3).Tip(10,f.Address).Key(5,f.Seen.Ticks)).ToArray());
   pairGrid.Sync(DataTrace.Pairs(t).Select(p=>new GridRow(p.Fact+p.B,p.Fact,p.A,p.Left??Fmt.None,p.B,p.Right??Fmt.None,p.Rule,p.Agree==true?"Concordam":p.Agree==false?"Divergem":"Sem comparação").Tint(1,Theme.Text3).Tint(3,Theme.Text3).Tint(5,Theme.Text3).Tint(6,p.Agree==true?Theme.Green:p.Agree==false?Theme.Red:Theme.Text3).Tip(5,p.Rule)).ToArray());
   var wrong=DataTrace.Contradictions(t);var sure=wrong.Where(c=>c.Direct).Select(c=>c.Text).ToArray();var signs=wrong.Where(c=>!c.Direct).Select(c=>c.Text).ToArray();traceNote.Text=wrong.Count>0?(sure.Length>0?"Divergência observada: "+string.Join(". ",sure)+". ":"")+(signs.Length>0?"Indício: "+string.Join(". ",signs)+". ":"")+"A proteção do motor não muda.":"Nenhuma contradição encontrada entre os dados recebidos. Um dado ausente aparece como não enviado, nunca como zero.";traceNote.ForeColor=wrong.Count>0?Theme.Red:Theme.Text3;
  }

  // ---- Costs: before, during and after a simulated trade.
  Grid costList,costSheet,viableGrid;FigureStrip costFigures;Label costNote;object costPick;
  Control BuildCosts(){
   costList=G("Momento","Token","Líquido","Bruto","Custo total").Widths(120,75,70,70,75).Right(2,3,4);costList.Empty="Nenhuma operação nesta carteira. Escolha um token no Pulse para ver a estimativa.";costSheet=G("Componente","Compra","Venda","Total","% da entrada").Widths(130,80,80,80,80).Right(1,2,3,4);costSheet.Fixed=true;costSheet.Empty="Os componentes não foram registrados para este item.";costFigures=new FigureStrip(128);costNote=L("");costNote.MaximumSize=new Size(Theme.S(760),0);
   costList.SelectionChanged+=delegate{if(costFilling||costList.SelectedRows.Count==0)return;if(!costList.Focused){costFilling=true;costList.Mark(costPick);costFilling=false;return;}costPick=costList.SelectedRows[0].Tag;ShowCosts();};
   viableGrid=G("Viabilidade","Preço","Referência").Widths(150,90,200).Right(1);viableGrid.Fixed=true;viableGrid.Empty="Sem análise da entrada para este item.";var costDeck=new Deck(true,8);costDeck.Add(Frame(costSheet),1,150).Add(Frame(viableGrid),1,150);
   var body=new Deck(false,8);body.Add(Frame(costList),1,300).Add(Stack(costDeck,costFigures,Strip(costNote)),1.6,420);return body;
  }
  bool costFilling;
  // Before the purchase: the numbers of now. After it: the ones recorded at the entry.
  Viability ViableFor(object tag){Token k;string a=tag as string;if(a!=null)return tokens.TryGetValue(a,out k)?Viable(k):null;var p=tag as Position;if(p!=null)return p.Facts==null?null:p.Facts.Costs;var t=tag as Trade;if(t==null||t.PositionId==null)return null;var s=sheets.FirstOrDefault(x=>x.Id==t.PositionId);if(s!=null)return s.Facts==null?null:s.Facts.Costs;p=book.Positions.FirstOrDefault(x=>x.PositionId==t.PositionId);return p==null||p.Facts==null?null:p.Facts.Costs;}
  TradeCosts CostsFor(object tag){var t=tag as Trade;if(t!=null)return CostsOf(t);var p=tag as Position;if(p!=null)return CostsOf(p);Token k;string a=tag as string;return a!=null&&tokens.TryGetValue(a,out k)?CostsBefore(k):null;}
  void RenderCosts(){
   if(costList==null)return;var rows=new List<GridRow>();Action<object,TradeCosts> add=(tag,c)=>rows.Add(new GridRow(tag,c.Moment,c.Title,Fmt.Signed(c.NetPnl),Fmt.Signed(c.GrossPnl),Fmt.Money(c.Total)).Tint(0,Theme.Text2).Tint(2,Sign(c.NetPnl)).Tint(3,Sign(c.GrossPnl)).Tip(0,c.Note));
   if(selected!=null&&tokens.ContainsKey(selected.Address))add(selected.Address,CostsBefore(selected));foreach(var p in book.Positions)add(p,CostsOf(p));foreach(var x in book.History.Where(h=>h.OutcomePnl.HasValue).Reverse().Take(200)){add(x,CostsOf(x));rows[rows.Count-1].Cells[0]=x.Time.ToString("dd/MM HH:mm");rows[rows.Count-1].Key(0,x.Time.Ticks);}
   costFilling=true;costList.Sync(rows);if(rows.Count>0&&(costPick==null||!rows.Any(r=>r.Tag.Equals(costPick))))costPick=rows[0].Tag;if(rows.Count==0)costPick=null;costList.Mark(costPick);costFilling=false;ShowCosts();
  }
  void ShowCosts(){var c=CostsFor(costPick);costFigures.Set(CostFigures(c));costSheet.Sync(CostRows(c));viableGrid.Sync(ViableRows(ViableFor(costPick)));costNote.Text=c==null?"Abra um token no Pulse para simular os custos antes da entrada.":c.Title+", "+c.Moment.ToLowerInvariant()+(c.Amount.HasValue?", entrada de "+Fmt.Money(c.Amount):"")+". "+(c.Note??"");}

  // ---- Results of the wallet on the screen, by period, version and strategy.
  Grid resultGrid;Label resultNote;
  Control BuildResults(){resultGrid=G("Recorte","Item","Compras","Fechadas","Acertos","PnL realizado","Custos registrados","Média por operação","Pior","Melhor").Widths(80,130,55,60,55,80,90,90,65,65).Right(2,3,4,5,6,7,8,9);resultGrid.Empty="Nenhuma operação nesta carteira.";resultNote=L("");resultNote.MaximumSize=new Size(Theme.S(1100),0);return Stack(Frame(resultGrid),Strip(resultNote));}
  static double? RegisteredCosts(IEnumerable<Trade> set){var a=set.ToArray();return a.Length==0||a.Any(x=>x.Costs==null)?(double?)null:a.Sum(x=>x.Costs.Total());}
  static GridRow Result(string cut,string item,IEnumerable<Trade> set){
   var a=set.ToArray();var closed=a.Where(x=>x.OutcomePnl.HasValue).Select(x=>x.OutcomePnl.Value).ToArray();double pnl=a.Sum(x=>x.Pnl??0);double? cost=RegisteredCosts(a);
   return new GridRow(cut+item,cut,item,a.Count(x=>x.Side=="Compra virtual"),closed.Length,closed.Length==0?Fmt.None:Fmt.Pct(100.0*closed.Count(x=>x>0)/closed.Length,0),Fmt.Signed(pnl),a.Length==0?"":Fmt.Money(cost),closed.Length==0?Fmt.None:Fmt.Signed(closed.Average()),closed.Length==0?Fmt.None:Fmt.Signed(closed.Min()),closed.Length==0?Fmt.None:Fmt.Signed(closed.Max())).Tint(0,Theme.Text3).Tint(5,Sign(pnl)).Tint(6,Theme.Text2).Tip(6,cost.HasValue?"Soma de gas, taxa, imposto, desvio e impacto.":a.Length==0?null:"Há operações anteriores à build 521, sem os componentes do custo registrados.");
  }
  internal List<GridRow> ResultRows(Book b){
   var rows=new List<GridRow>();if(b.History.Count==0)return rows;rows.Add(Result("Período","Nesta sessão",b.History.Where(InSession)));rows.Add(Result("Período","Hoje",b.History.Where(x=>x.Time.ToLocalTime().Date==DateTime.Now.Date)));rows.Add(Result("Período","Todo o histórico",b.History));
   foreach(var g in b.History.GroupBy(x=>x.Engine??"Legado").OrderByDescending(g=>g.Max(x=>x.Time)))rows.Add(Result("Versão do motor",g.Key,g));foreach(var g in b.History.GroupBy(x=>x.Strategy??"Manual").OrderByDescending(g=>g.Count()))rows.Add(Result("Estratégia",Names.Label(g.Key),g));foreach(var g in b.History.GroupBy(x=>x.EntryProfile??"Sem perfil").OrderByDescending(g=>g.Count()))rows.Add(Result("Perfil",g.Key,g));return rows;
  }
  bool InSession(Trade x){return x.Time.ToUniversalTime()>=sessionStarted;}
  static double Realized(IEnumerable<Trade> set){return set.Sum(x=>x.Pnl??0);}
  void RenderResults(){resultGrid.Sync(ResultRows(book));resultNote.Text="Carteira exibida: "+Names.Label(BookName())+". O histórico e os limites de risco continuam os mesmos depois de atualizar ou reiniciar o programa. Compras e vendas são contadas no dia e na sessão em que aconteceram.";}
  // What a wallet is used for, so that its balance is not mistaken for the agent's.
  internal string WalletRole(string name){return ActiveBookNames().Contains(name)?"Agente agora":name=="Legado/manual"?"Ordens manuais":"Parada, sem uso agora";}
  // Money of one wallet. Null when a position has no known value; one in quarantine counts as lost.
  internal double? Equity(Book b){double sum=b.Cash;foreach(var p in b.Positions){var v=RiskValue(p);if(!v.HasValue)return null;sum+=v.Value;}return sum;}

  // ---- Health of the sources
  Grid sourceGrid;
  static string Ms(double? v){return v.HasValue?Math.Round(v.Value)+" ms":Fmt.None;}
  void RenderSourceHealth(){
   var stale=StaleBySource();var states=Sources();Func<string,bool> bad=name=>states.Any(x=>x.Name==name&&x.Failing);sourceGrid.Sync(HealthBySource().OrderBy(s=>bad(s.Name)?0:1).Select(s=>{int old;stale.TryGetValue(s.Name,out old);var row=new GridRow(s.Name,s.Name,s.Sent,Fmt.Pct(s.Transport),Fmt.Pct(s.Useful),Ms(s.Mean),Ms(s.Median),Ms(s.P95),s.Partial,s.Empty,s.Insufficient,s.HttpErrors,s.Timeouts+s.NoAnswer+s.BadRequests+s.ProviderErrors+s.NotYet,s.Cached,s.Avoided,old,s.LastValid==DateTime.MinValue?"nenhuma":Fmt.Ago(s.LastValid));
    foreach(int i in new[]{4,5,6,12,13})row.Tint(i,Theme.Text2);foreach(var x in new[]{new{I=7,N=s.Partial},new{I=8,N=s.Empty},new{I=9,N=s.Insufficient},new{I=10,N=s.HttpErrors},new{I=11,N=s.Timeouts+s.NoAnswer+s.BadRequests+s.ProviderErrors+s.NotYet},new{I=14,N=old}})row.Tint(x.I,x.N>0?Theme.Amber:Theme.Text3);
    row.Tint(2,!s.Transport.HasValue?Theme.Text3:s.Transport>=95?Theme.Green:s.Transport>=80?Theme.Amber:Theme.Red).Tint(3,!s.Useful.HasValue?Theme.Text3:s.Useful>=90?Theme.Green:s.Useful>=60?Theme.Amber:Theme.Red);
    row.Tip(1,"Consultas enviadas pela rede. Cache e pausas locais não contam. Recebidos: "+(s.Bytes/1048576.0).ToString("0.0",CultureInfo.InvariantCulture)+" MB.").Tip(2,"Respostas recebidas sem erro ÷ consultas enviadas.").Tip(3,"Respostas com o conteúdo necessário ÷ consultas enviadas.").Tip(6,"95% das consultas da amostra foram mais rápidas que isto. A amostra junta até 512 consultas recentes de cada endpoint da fonte.").Tip(7,"Lote do RPC em que faltou um campo obrigatório. Campo opcional ausente é normal: "+s.OptionalGaps+".").Tip(8,"Resposta sem nenhum item. Buscas de eventos sem evento são normais e não entram aqui: "+s.NoEvents+".").Tip(9,"HTTP 200 sem o conteúdo que o programa precisa, ou texto que não pôde ser lido.").Tip(11,"Esgotaram o tempo: "+s.Timeouts+". Falha de DNS (a rede do computador): "+s.Dns+". Outras sem resposta: "+(s.NoAnswer-s.Dns)+". Recusadas pelo nó por erro de parâmetros: "+s.BadRequests+". O nó ainda não tinha o bloco, e a mesma consulta é repetida: "+s.NotYet+". Outros erros do provedor: "+s.ProviderErrors+".").Tip(10,"Erros HTTP, incluindo limite 429: "+s.Limited+".").Tip(13,"Consultas que o programa deixou de fazer para respeitar o limite da fonte.").Tip(14,"Tokens no radar com a leitura desta fonte fora da validade.").Tip(15,s.LastStatus);var now=states.FirstOrDefault(x=>x.Name==s.Name);return now==null?row.Insert(1,Fmt.None,Theme.Text3):row.Insert(1,SourceStatus.Label(now.State),SourceStatus.Tint(now.State),now.Detail);}).ToArray());
  }
 }
}
