using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Networks, Analysis: the record of the operations, what each one got right and wrong, and the reports. It only listens. No rule reads anything that is written here.
 public partial class MainForm {
  sealed class PostOpenCase {public string Id;public double Spent;public AssetKey Asset;}
  sealed class PostSeenPrice {public double Price;public DateTime At;}
  internal PostKeeper post;internal NetAdapter postNet;DateTime postSince,postNext;bool postAsking;readonly Dictionary<string,Tuple<int,Trade>> postRead=new Dictionary<string,Tuple<int,Trade>>(StringComparer.Ordinal);
  readonly ConcurrentDictionary<string,PostOpenCase> postOpen=new ConcurrentDictionary<string,PostOpenCase>(StringComparer.Ordinal);readonly ConcurrentDictionary<string,PostSeenPrice> postFirst=new ConcurrentDictionary<string,PostSeenPrice>(StringComparer.Ordinal);
  internal string PostFolder{get{return Path.Combine(folder,PostKeeper.Study);}}
  partial void PostStart(){if(Studies.On(StudiesP2.Review))PostBegin();}
  void PostBegin(){
   postSince=DateTime.UtcNow;postRead.Clear();postOpen.Clear();var k=post=new PostKeeper(PostFolder,Chains.Bsc,Chains.Solana,Chains.Ethereum){Build=BuildNumber};TradeFeed.Listen(PostKeeper.Study,k.Hear);MarketFeed.Listen(PostKeeper.Study,p=>k.Hear(p));Moments.Listen(PostKeeper.Study,PostHeard);LogTaps.Listen(PostKeeper.Study,"position_monitor",PostWatched);PostBook.Use(k.Stores);
  }
  partial void PostClose(){
   var k=post;if(k==null)return;Guard("Análise: últimas operações",()=>PostRead(true));post=null;TradeFeed.Silence(PostKeeper.Study);MarketFeed.Silence(PostKeeper.Study);Moments.Silence(PostKeeper.Study);LogTaps.Silence(PostKeeper.Study);PostBook.Use(null);k.Close();
  }
  partial void PostTick(DateTime now){
   RoomTick(now);   bool on=Studies.On(StudiesP2.Review);if(on&&post==null)PostBegin();else if(!on&&post!=null)PostClose();if(post==null)return;
   Guard("Análise: operações da BNB Chain",()=>PostRead(false));post.Step();if(now>=postNext){postNext=now.AddSeconds(10);PostAsk(now);}RenderPost();
  }

  // ---- BNB Chain. The wallets are read here, in the thread that writes them, and the engine does not know it.
  static string PostKey(string address,DateTime opened){return address.ToLowerInvariant()+"|"+opened.ToUniversalTime().Ticks;}
  void PostRead(bool last){
   // Until the permanent history says which cohort this is, nothing is written under the wrong one. Without that history the parameters name it.
   if(books==null||!last&&journal!=null&&string.IsNullOrEmpty(journal.Now.Cohort)&&(DateTime.UtcNow-postSince).TotalMinutes<3)return;Dictionary<string,TradeSheet> byId=null;var k=post;
   foreach(var pair in books){
    var b=pair.Value;var h=b.History;Tuple<int,Trade> seen;int from=postRead.TryGetValue(pair.Key,out seen)&&seen.Item1<=h.Count&&(seen.Item1==0||object.ReferenceEquals(h[seen.Item1-1],seen.Item2))?seen.Item1:0;if(from==h.Count&&seen!=null)continue;
    if(byId==null){byId=new Dictionary<string,TradeSheet>(StringComparer.Ordinal);foreach(var s in sheets)if(!string.IsNullOrEmpty(s.Id))byId[s.Id]=s;}
    var open=b.Positions.Where(p=>!string.IsNullOrEmpty(p.PositionId)).GroupBy(p=>p.PositionId).ToDictionary(g=>g.Key,g=>g.First(),StringComparer.Ordinal);
    for(int i=from;i<h.Count;i++){
     var t=h[i];if(string.IsNullOrEmpty(t.PositionId)||!PublicApi.IsAddress(t.Address))continue;Position p;open.TryGetValue(t.PositionId,out p);TradeSheet s;byId.TryGetValue(t.PositionId,out s);bool now=t.Time.ToUniversalTime()>=postSince;
     if(t.Side==Ledger.Purchase){
      var f=p!=null?p.Facts:s!=null?s.Facts:null;Token live;tokens.TryGetValue(t.Address,out live);
      var e=PostBnb.Entry(pair.Key,t,p!=null?p.EntryPair:s!=null?s.Pair:null,p!=null?p.EntryDex:s!=null?s.Dex:null,f,now&&live!=null?live.Creator:null,p!=null?StudyRules.Duration(p.MaxMinutes):0,p!=null&&p.EntryLiquidity>0?p.EntryLiquidity:s!=null?s.EntryLiquidity:null,now?ActiveCohort():PostBnb.OldCohort(t.Engine,f==null?null:f.Config),now?null:"histórico da carteira");if(e==null){if(now)k.Of(Chains.Bsc).Count("compras sem preço ou custo registrado");continue;}
      PostSeenPrice first;if(now&&postFirst.TryGetValue(e.Asset.Address,out first)&&first.At<=e.At){e.DiscoveryPrice=first.Price;e.DiscoveredAt=first.At;}TradeFeed.Publish(e);if(!now&&p!=null)k.Hear(PostOpenPast(pair.Key,p));
     }else if(t.Side==Ledger.Sale){bool drained=s!=null?s.Drained:(t.Thesis??"").Contains("liquidez zerada");var x=PostBnb.Sale(pair.Key,t,t.OutcomePnl.HasValue&&s!=null?s.ExitLiquidity:null,drained);if(x==null)continue;TradeFeed.Publish(x);if(!now&&x.Final&&s!=null)k.Hear(PostBnb.Past(s));}
    }
    postRead[pair.Key]=Tuple.Create(h.Count,h.Count==0?null:h[h.Count-1]);
   }
   postOpen.Clear();foreach(var pair in books)foreach(var p in pair.Value.Positions)if(!string.IsNullOrEmpty(p.PositionId)&&PublicApi.IsAddress(p.Address))postOpen[PostKey(p.Address,p.Created)]=new PostOpenCase{Id=p.PositionId,Spent=p.InitialCost>0?p.InitialCost:p.Cost,Asset=new AssetKey(p.Address,p.EntryPair,p.EntryDex)};
  }
  static TradePast PostOpenPast(string wallet,Position p){
   Func<double?,double?> usd=v=>v.HasValue&&p.InitialCost>0?v.Value/100*p.InitialCost:(double?)null;Func<DateTime?,DateTime?> at=d=>d.HasValue?(DateTime?)d.Value.ToUniversalTime():null;
   return new TradePast{Chain=Chains.Bsc,Wallet=wallet,PositionId=p.PositionId,BestGross=p.BestGross,WorstGross=p.WorstGross,BestNet=usd(p.BestNet),WorstNet=usd(p.WorstNet),LowLiquidity=p.LowLiquidity,BestGrossAt=at(p.BestGrossAt),BestNetAt=at(p.BestNetAt),WorstNetAt=at(p.WorstNetAt),Readings=p.Readings??0};
  }
  // A quote or a refusal of the engine, in the instant in which it happened.
  void PostHeard(Moment m){
   var k=post;var t=m.Token;if(k==null||t==null||!PublicApi.IsAddress(t.Address))return;
   if(m.Kind==MomentKind.Quote){
    k.Beat(Chains.Bsc);string ca=t.Address.ToLowerInvariant();k.Met(Chains.Bsc,ca,m.At);bool good=ObservationResearch.MarketQuote(t)&&!t.Frozen;if(good&&!postFirst.ContainsKey(ca)){if(postFirst.Count>=20000)postFirst.Clear();postFirst[ca]=new PostSeenPrice{Price=t.Price.Value,At=m.At};}
    if(k.Wants(Chains.Bsc,Chains.Bsc+"|"+ca)&&t.Seen!=DateTime.MinValue)k.Hear(new TradeMark{Asset=AssetKey.Of(t),Source=t.Source,KnownAt=t.Seen.ToUniversalTime(),Price=good?t.Price:null,Liquidity=t.Liquidity,Why=good?null:t.Frozen?"cotação congelada":"preço ou liquidez não verificável"});
   }else if(m.Kind==MomentKind.Refusal){
    // The same limits as the learning data: a token whose market cannot be read was not an opportunity that was lost.
    if(LearnKeeper.Outside(t,m.At)!=null||journal!=null&&string.IsNullOrEmpty(journal.Now.Cohort)||(m.Reason??"").StartsWith("Observando",StringComparison.Ordinal))return;
    var r=PostBnb.Refusal(t,m.Wallet,m.Reason,m.At,ActiveCohort(),Viable(t),SecurityGate(t));if(r!=null)TradeFeed.Publish(r);
   }
  }
  // What the monitor calculated for one position: the price and the result of selling now with every cost.
  void PostWatched(object[] v){
   var k=post;if(k==null||v.Length<21||!(v[3] is DateTime))return;string ca=Convert.ToString(v[0],CultureInfo.InvariantCulture);PostOpenCase c;if(!postOpen.TryGetValue(PostKey(ca,(DateTime)v[3]),out c))return;double? price=v[8] as double?,liquidity=v[10] as double?,pct=v[20] as double?;if(!(price>0))return;
   Token t;string alert=tokens.TryGetValue(ca,out t)?PaperProfile.KnownGate(t):null;if(alert!=null&&!alert.StartsWith("Alerta critico",StringComparison.Ordinal))alert=null;
   k.Hear(new TradeMark{Asset=c.Asset,PositionId=c.Id,Source="monitor",KnownAt=DateTime.UtcNow,Price=price,Liquidity=liquidity,Net=pct.HasValue?pct.Value/100*c.Spent:(double?)null,Alert=alert});
  }
  // The price after the sale of BNB Chain. The scanner of the other networks brings theirs.
  void PostAsk(DateTime now){
   if(postAsking||!Studies.On(StudiesP2.After))return;var k=post;var store=k.Of(Chains.Bsc);if(!store.Loaded)return;if(postNet==null)postNet=new BnbAdapter(new NetAccess(Chains.Find(Chains.Bsc),StudiesP2.After,new NetNode[0]));var net=postNet;postAsking=true;
   Task.Run(()=>{try{PostBnb.Follow(net,store,now,k.Hear);}catch(Exception e){DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Preço depois da venda",e.GetType().Name,"a próxima tentativa é em 10 s");}finally{postAsking=false;}});
  }

  // ---- Screen
  FigureStrip postFigures;Grid postCases,postFindings,postRules;RichTextBox postOne,postText;ComboBox postChain,postCohort,postReport;Label postNote;Sections postPages;string postStamp,postShown;bool postBusy,postFilling;string[] postCohorts=new string[0];
  static readonly string[] PostChains={Chains.Bsc,Chains.Solana,Chains.Ethereum};static readonly string[] PostReports={"Acumulado","Última hora","Últimas 6h","Últimas 12h","Últimas 24h","Comparação entre redes","Armazenamento"};
  sealed class PostView {public Figure[] Figures;public GridRow[] Cases,Findings,Rules;public string Text;public string[] Cohorts;public string Cohort;}
  partial void PostPage(List<StudyPage> to){
   postFigures=new FigureStrip(150);postChain=Choice(PostChains.Select(c=>(object)Chains.Find(c).Name).ToArray());postChain.SelectedIndex=0;postCohort=Choice("Mais recente");postCohort.SelectedIndex=0;postReport=Choice(PostReports.Cast<object>().ToArray());postReport.SelectedIndex=0;
   postCases=G("Token","Carteira","Fechada","Resultado","Líquido","Maior alta","Maior queda","1h depois","A saída","Motivo da venda").Widths(88,84,92,74,64,74,78,70,150,230).Right(3,4,5,6,7);postCases.Empty="Nenhuma operação fechada nesta rede e nesta coorte.";postCases.SelectionChanged+=delegate{if(!postFilling)PostDetail();};
   postFindings=G("Grupo","O que foi visto","Casos","De","Parte","Resultado","Leitura").Widths(120,290,54,54,60,84,420).Right(2,3,4,5);postFindings.Empty="As conclusões aparecem depois da primeira operação fechada.";postFindings.Fixed=true;
   postRules=G("Regra","Tipo","Tokens","Subiram","Caíram","Não compensariam","Na janela","Sem cotação","Comprados depois").Widths(330,130,70,70,70,120,80,96,120).Right(2,3,4,5,6,7,8);postRules.Empty="Nenhuma recusa acompanhada nesta rede e nesta coorte.";postOne=R();postText=R();postNote=L("");postNote.MaximumSize=new Size(Theme.S(900),0);
   postPages=new Sections(new[]{"Operações","Acertos e erros","Rejeitadas","Relatórios"},new Deck(true,8).Add(Frame(postCases),1.4,160).Add(Frame(postOne,8),1,120),Frame(postFindings),Frame(postRules),Stack(Frame(postText,8),Strip(new Picker(postReport,290,"Relatório"),B("Abrir pasta",delegate{Directory.CreateDirectory(PostFolder);System.Diagnostics.Process.Start(PostFolder);},Tone.Quiet,"folder"))));
   Action again=()=>{postStamp=null;RenderPost();};postPages.Changed=i=>again();postChain.SelectedIndexChanged+=delegate{postFilling=true;postCohort.SelectedIndex=0;postFilling=false;again();};postCohort.SelectedIndexChanged+=delegate{if(!postFilling)again();};postReport.SelectedIndexChanged+=delegate{again();};
   to.Add(new StudyPage{Title="Análise",Content=Stack(postPages,postFigures,Strip(new Picker(postChain,170,"Rede"),new Picker(postCohort,330,"Coorte"),postNote)),Render=again});
  }
  bool PostVisible{get{return postPages!=null&&Showing("Redes")&&netSections!=null&&netSections.Index<netPages.Count&&netPages[netSections.Index].Title=="Análise";}}
  void PostDetail(){
   var k=post;if(k==null||postCases.SelectedRows.Count==0){SetText(postOne,"Escolha uma operação para ver o motivo da compra, o da venda, o que aconteceu depois e as conclusões.");return;}string id=Convert.ToString(postCases.SelectedRows[0].Tag);var c=k.Of(PostChains[postChain.SelectedIndex]).Cases(x=>x.Id==id).FirstOrDefault();
   if(c!=null)SetText(postOne,PostWriter.One(c,k.Zone)+"\n"+string.Join("\n",PostReview.Of(c).Where(f=>f.Hit!=true&&!f.Code.StartsWith("saida_",StringComparison.Ordinal)).Select(f=>f.Name+" ["+Finding.Label(f.Nature).ToLowerInvariant()+"]. "+f.Text)));
  }
  void RenderPost(){
   if(!PostVisible)return;var k=post;if(k==null){postNote.Text="A análise pós-operação está desligada em Configurações.";return;}
   var store=k.Of(PostChains[postChain.SelectedIndex]);string pick=postCohort.SelectedIndex<=0?null:Convert.ToString(postCohort.SelectedItem),stamp=postChain.SelectedIndex+"|"+pick+"|"+postPages.Index+"|"+postReport.SelectedIndex+"|"+DateTime.UtcNow.Ticks/(20*TimeSpan.TicksPerSecond)+"|"+store.Loaded;if(postBusy||stamp==postStamp)return;postStamp=stamp;postBusy=true;int page=postPages.Index,report=postReport.SelectedIndex;
   Task.Run(()=>PostLook(k,store,pick,page,report)).ContinueWith(done=>{try{if(IsHandleCreated&&!closing)BeginInvoke((Action)(()=>{postBusy=false;if(done.IsFaulted){postNote.Text="A tela não foi atualizada: "+done.Exception.GetBaseException().GetType().Name;return;}PostShow(k,store,done.Result);if(postStamp!=null&&postStamp.Split('|')[0]!=postChain.SelectedIndex.ToString())postStamp=null;}));else postBusy=false;}catch(InvalidOperationException){postBusy=false;}});
  }
  void PostShow(PostKeeper k,PostStore store,PostView v){
   if(!v.Cohorts.SequenceEqual(postCohorts)){postFilling=true;string old=postCohort.SelectedIndex<=0?null:Convert.ToString(postCohort.SelectedItem);postCohorts=v.Cohorts;postCohort.Items.Clear();postCohort.Items.Add("Mais recente");foreach(var c in v.Cohorts)postCohort.Items.Add(c);int at=old==null?0:postCohort.Items.IndexOf(old);postCohort.SelectedIndex=Math.Max(0,at);postFilling=false;}
   postFigures.Set(v.Figures);if(v.Cases!=null){postFilling=true;postCases.Sync(v.Cases);postFilling=false;PostDetail();}if(v.Findings!=null)postFindings.Sync(v.Findings);if(v.Rules!=null)postRules.Sync(v.Rules);if(postReport.SelectedIndex==6&&postPages.Index==3)v.Text=RoomText();if(v.Text!=null&&v.Text!=postShown){postShown=v.Text;SetText(postText,v.Text);}
   postNote.Text=k.Fault!=null?"Atenção: "+k.Fault+". Nada foi perdido da memória, e a gravação é tentada de novo.":!store.Loaded?"Lendo o registro.":"Tudo aqui é simulado e visto depois do fato. "+(v.Cohort==null?"Nada registrado nesta rede ainda.":"Coorte mostrada: "+v.Cohort+".");
  }
  // It runs in the background, over copies.
  static PostView PostLook(PostKeeper k,PostStore store,string pick,int page,int report){
   var all=store.Cases();var no=store.Refusals();var names=all.Select(c=>new{K=c.Entry.Cohort,c.Entry.At}).Concat(no.Select(r=>new{K=r.First.Cohort,r.First.At})).GroupBy(x=>x.K).OrderByDescending(g=>g.Max(x=>x.At)).Select(g=>g.Key).ToArray();string cohort=pick!=null&&names.Contains(pick)?pick:names.FirstOrDefault();
   var mine=all.Where(c=>c.Entry.Cohort==cohort).ToArray();var closed=mine.Where(c=>c.Closed.HasValue).OrderByDescending(c=>c.Closed).ToArray();var refused=no.Where(r=>r.First.Cohort==cohort).ToArray();double net=closed.Sum(c=>c.Net.Value);var exits=closed.Select(c=>PostReview.Exit(c)).ToArray();int known=exits.Count(x=>x!=ExitResult.Unknown),open=closed.Count(c=>PostReview.State(c)==OutcomeState.Open);Func<int,int,string> rest=(wait,none)=>(wait>0?wait+" na janela, ":"")+none+" sem cotação";
   var asked=refused.Where(r=>r.Clean&&!r.Bought.HasValue).ToArray();int later=asked.Count(r=>PostPatterns.State(r)==OutcomeState.Open);var clean=asked.Select(r=>PostPatterns.Judge(r)).ToArray();double? costs=closed.Length>0&&closed.All(c=>c.Costs.HasValue)?(double?)closed.Sum(c=>c.Costs.Value):null;
   var stuck=mine.Where(c=>!c.Closed.HasValue&&c.IsolatedAt.HasValue).ToArray();var v=new PostView{Cohorts=names,Cohort=cohort};v.Figures=new[]{new Figure("Operações fechadas",closed.Length.ToString(),null,(mine.Length-closed.Length)+" abertas"+(stuck.Length>0?", "+stuck.Length+(stuck.Length==1?" isolada":" isoladas"):""),stuck.Length>0?PostWriter.Isolated(stuck).Trim():null),new Figure("Resultado líquido",closed.Length==0?Fmt.None:Fmt.Signed(net),closed.Length==0?(Color?)null:Sign(net),closed.Count(c=>c.Net>0)+" com ganho","Soma do que voltou para a carteira menos o que saiu, com todos os custos."),new Figure("Custos",Fmt.Money(costs),null,closed.Length>0&&!costs.HasValue?"falta uma parte":"já descontados"),
    new Figure("Saídas que protegeram",known==0?Fmt.None:exits.Count(x=>x==ExitResult.AvoidedLoss||x==ExitResult.KeptGain)+" de "+known,Theme.Green,rest(open,exits.Length-known-open),"Pelo preço de 1 hora depois da venda."),new Figure("Saídas cedo demais",known==0?Fmt.None:exits.Count(x=>x==ExitResult.GaveUpGain||x==ExitResult.Missed)+" de "+known,Theme.Amber,exits.Count(x=>x==ExitResult.GaveUpGain)+" sacrificaram lucro","Mantida por mais 1 hora, a posição daria pelo menos 10 pontos a mais."),
    new Figure("Rejeitadas que subiram",clean.Count(x=>x!=RefusedResult.Unknown)==0?Fmt.None:clean.Count(x=>x==RefusedResult.Rose)+" de "+clean.Count(x=>x!=RefusedResult.Unknown),null,rest(later,clean.Count(x=>x==RefusedResult.Unknown)-later),"Só as recusadas por mercado ou custo, com contrato aprovado. Resultado hipotético.")};
   if(page==0)v.Cases=closed.Take(500).Select(c=>{var x=PostReview.Exit(c);var h=c.After==null?null:c.After.At(PostReview.Judged);return new GridRow(c.Id,string.IsNullOrEmpty(c.Entry.Symbol)?Fmt.Short(c.Address):c.Entry.Symbol,Names.Label(c.Entry.Wallet),TimeZoneInfo.ConvertTimeFromUtc(c.Closed.Value,k.Zone).ToString("dd/MM HH:mm"),Fmt.Signed(c.Net),Fmt.Change(c.NetPct),PostReview.Rise(c),PostReview.Fall(c),h==null?PostReview.Waits(c.After,PostReview.Judged)?"na janela":"sem cotação":h.Change.HasValue?Fmt.Change(h.Change):"sem cotação",PostReview.State(c)==OutcomeState.Open?"ainda na janela":PostReview.Name(x),Names.Human(c.Exit.Reason)).Tint(3,Sign(c.Net)).Tint(4,Sign(c.Net)).Tint(8,PostTint(x)).Tint(9,Theme.Text2).Tip(0,c.Address).Tip(9,Names.Human(c.Exit.Reason)).Key(2,c.Closed.Value.Ticks);}).ToArray();
   if(page==1)v.Findings=PostFound(closed,all,no);
   if(page==2)v.Rules=PostPatterns.Rules(refused).Select(r=>new GridRow(r.Code,r.Name,r.Kind==RefusalKind.Safety?"Segurança":r.Kind==RefusalKind.Data?"Dado desconhecido":r.Kind==RefusalKind.Cost?"Custo":r.Kind==RefusalKind.Portfolio?"Carteira":"Mercado",r.Tokens,r.Rose,r.Fell,r.Flat,r.Waiting,r.Unknown,r.Bought).Tint(1,r.Kind==RefusalKind.Safety?Theme.Amber:Theme.Text2).Tip(3,r.Kind==RefusalKind.Safety||r.Kind==RefusalKind.Data?"Uma alta não torna seguro um contrato recusado.":"Subiu o bastante para pagar os custos e render "+PostPatterns.RoseNet+"%, com liquidez. É hipotético.")).ToArray();
   if(page==3)v.Text=report==5?PostCompare.Text(k.Stores):report==6?null:PostTextOf(store,report);return v;
  }
  static Color PostTint(ExitResult x){return x==ExitResult.AvoidedLoss||x==ExitResult.KeptGain?Theme.Green:x==ExitResult.GaveUpGain||x==ExitResult.Missed?Theme.Amber:Theme.Text2;}
  static GridRow[] PostFound(PostCase[] closed,PostCase[] all,PostRefusal[] no){
   var rows=new List<GridRow>();foreach(var t in PostReview.Tally(closed))rows.Add(new GridRow(t.Code,"Operação",t.Name,t.Hits,t.Of,Fmt.Pct(t.Rate,0),t.Hits>0?Fmt.Signed(t.Net):Fmt.None,(t.Waiting>0?"Ainda na janela: "+t.Waiting+". ":"")+(t.Unknown>0?"Dado indisponível em "+t.Unknown+". ":"")+(t.Of<PostWriter.FewClosed?"Amostra pequena.":"")).Tint(5,t.Hits>0?Sign(t.Net):Theme.Text3).Tint(6,Theme.Text2));
   int losses,warned;var avoid=PostPatterns.Avoidable(closed,all,no,out losses,out warned);if(losses>0)rows.Add(new GridRow("evitavel","Evitáveis","Prejuízos com algum aviso já conhecido na compra",warned,losses,Fmt.Pct(100.0*warned/losses,0),Fmt.None,"Um aviso não prova que a compra estava errada. Veja abaixo quantos ganhos tinham o mesmo.").Tint(6,Theme.Text2));
   foreach(var r in avoid.Where(r=>r.Losses+r.Wins>0).OrderBy(r=>r.Blocked))rows.Add(new GridRow("aviso_"+r.Code,"Aviso",r.Name,r.Losses,r.Losses+r.Wins,Fmt.Pct(100.0*r.Losses/(r.Losses+r.Wins),0),Fmt.Signed(r.Blocked),"Prejuízos: "+Fmt.Signed(r.Lost)+". Ganhos com o mesmo aviso: "+r.Wins+", "+Fmt.Signed(r.Won)+".").Tint(5,Sign(r.Blocked)).Tint(6,Theme.Text2));
   foreach(var p in PostPatterns.Of(closed).Take(30))rows.Add(new GridRow(p.Code,"Característica",p.Name+(p.Cut.HasValue?" acima de "+PostPatterns.Number(p.Cut):""),p.HitWinners,p.Winners,Fmt.Pct(p.WinShare,0),Fmt.None,"Perdedoras: "+p.HitLosers+" de "+p.Losers+". "+char.ToUpper(p.Text[0],CultureInfo.InvariantCulture)+p.Text.Substring(1)).Tint(6,p.Confirmed?Theme.Cyan:Theme.Text2).Tip(6,p.Text));return rows.ToArray();
  }
  static string PostTextOf(PostStore store,int report){
   try{
    if(report==0){string path=Path.Combine(store.Folder,"acumulado.txt");return File.Exists(path)?File.ReadAllText(path):"O relatório acumulado é feito a cada hora cheia. O primeiro ainda não saiu.";}
    string size=PostWindow.Sizes[report-1]+"h";string to=Path.Combine(store.Folder,"relatorios");var last=!Directory.Exists(to)?null:Directory.GetFiles(to,size+"-*.txt").OrderByDescending(f=>f,StringComparer.Ordinal).FirstOrDefault();return last==null?"Ainda não há relatório de "+size+" nesta rede. Ele sai quando o período termina.":File.ReadAllText(last);
   }catch(IOException){return "O relatório está sendo gravado. Ele aparece em instantes.";}catch(UnauthorizedAccessException){return "O Windows não deixou ler o relatório.";}
  }

  // ---- Reports and export
  partial void PostReport(List<StudyReport> to){
   to.Add(new StudyReport{Front="P2-D",Title="Armazenamento por rede",Text=RoomText().Replace("\r\n","\n")});var k=post;if(k==null)return;if(k.Stores.Any(s=>s.Cases().Length+s.Refusals().Length>0))to.Add(new StudyReport{Front="P2-D",Title="Comparação entre redes",Text=PostCompare.Text(k.Stores).Replace("\r\n","\n")});foreach(var s in k.Stores){var all=s.Cases();var no=s.Refusals();if(all.Length+no.Length==0)continue;to.Add(new StudyReport{Front="P2-D",Title="Análise pós-operação, "+Chains.Find(s.Chain).Name,Text=PostWriter.Total(s.Chain,all,no,s.HoursNow(),s.CountsNow(),s.Damaged,DateTime.UtcNow,k.Zone,s.FunnelNow()).Replace("\r\n","\n")});}
  }
  partial void PostExport(string stage){
   string to=Path.Combine(stage,PostKeeper.Study);if(room!=null){Directory.CreateDirectory(to);File.WriteAllText(Path.Combine(to,"armazenamento.txt"),RoomText(),new UTF8Encoding(true));}var k=post;if(k==null)return;foreach(var s in k.Stores){
    var all=s.Cases();var no=s.Refusals();if(all.Length+no.Length==0)continue;string mine=Path.Combine(to,s.Chain);Directory.CreateDirectory(mine);File.WriteAllText(Path.Combine(mine,"acumulado.txt"),PostWriter.Total(s.Chain,all,no,s.HoursNow(),s.CountsNow(),s.Damaged,DateTime.UtcNow,k.Zone,s.FunnelNow()),new UTF8Encoding(true));PostTable.Write(Path.Combine(mine,"aprendizado-"+s.Chain+".csv"),s.Chain,all,no);
    var js=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue};File.WriteAllLines(Path.Combine(mine,"operacoes.ndjson"),all.Select(c=>js.Serialize(c)));File.WriteAllLines(Path.Combine(mine,"recusas.ndjson"),no.Select(r=>js.Serialize(r)));
    string table=Path.Combine(s.Folder,"evolucao.csv");if(File.Exists(table))File.Copy(table,Path.Combine(mine,"evolucao.csv"),true);}
  }
 }
}
