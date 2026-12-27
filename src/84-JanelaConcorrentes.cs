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
 // Study of rival tokens inside the program. It reads the radar, asks prices only for its own open cases and writes to its own files.
 public partial class MainForm {
  const int RivalSlots=30,RivalPerCase=5;const double RivalFloor=1000;
  Dictionary<string,RivalTrack> rivalTracks=new Dictionary<string,RivalTrack>(StringComparer.OrdinalIgnoreCase);List<RivalCase> rivalCases=new List<RivalCase>();List<RivalGroup> rivalGroups=new List<RivalGroup>();
  readonly Timer rivalTimer=new Timer();readonly Dictionary<string,string> rivalSaid=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);bool rivalReady,rivalBusy,rivalFault;int rivalNoRoom;DateTime rivalSaved,rivalTime;string rivalIssue,rivalPicked;
  string RivalFile(){return Path.Combine(folder,"concorrentes.json");}

  void StartRivals(){
   if(rivalReady)return;rivalReady=true;
   try{var saved=Recover(RivalFile(),"Estudo de concorrentes",text=>{var x=js.Deserialize<RivalSave>(text);if(x==null||x.Tracks==null||x.Cases==null||x.Tracks.Any(t=>t==null||!PublicApi.IsAddress(t.Address))||x.Cases.Any(c=>c==null||c.Entries==null||c.Entries.Any(e=>e==null||e.Study==null||e.Fate==null||!PublicApi.IsAddress(e.Study.Address)||!(e.Study.Entry>0))))throw new Exception("Estudo de concorrentes inválido");return x;});
    if(saved!=null){foreach(var t in saved.Tracks)rivalTracks[t.Key]=t;rivalCases=saved.Cases;}}
   catch(Exception){rivalFault=true;Log("Estudo de concorrentes ilegível. O arquivo foi preservado e novos casos ficam suspensos.");}
   FormClosing+=delegate{rivalTimer.Stop();SaveRivals();};Disposed+=delegate{rivalTimer.Dispose();};rivalTimer.Interval=15000;rivalTimer.Tick+=async delegate{await RivalTick();};rivalTimer.Start();
  }
  async Task RivalTick(){
   if(!rivalReady||rivalBusy||closing)return;rivalBusy=true;
   try{await AdvanceRivals();if(closing)return;if(DateTime.UtcNow-rivalTime>=TimeSpan.FromSeconds(30))using(ui.Step("Concorrentes"))ReviewRivals(DateTime.UtcNow);if(DateTime.UtcNow-rivalSaved>TimeSpan.FromMinutes(5))SaveRivals();rivalIssue=null;}
   catch(Exception e){rivalIssue="Estudo de concorrentes falhou: "+e.GetType().Name;}finally{rivalBusy=false;}
   if(!closing)RenderRivals();
  }
  void ReviewRivals(DateTime now){
   foreach(var t in tokens.Values)if(t.ManualSource==null&&t.Seen!=DateTime.MinValue&&!string.IsNullOrEmpty(t.Pair)){string k=ObservationResearch.Key(t);RivalTrack x;if(!rivalTracks.TryGetValue(k,out x))rivalTracks[k]=x=RivalTrack.Of(t);x.Read(t);}
   if(rivalTracks.Count>RivalEngine.Cap||rivalTracks.Values.Any(t=>now-t.LastQuote>RivalEngine.Memory))rivalTracks=rivalTracks.Where(x=>now-x.Value.LastQuote<=RivalEngine.Memory).OrderByDescending(x=>x.Value.LastQuote).Take(RivalEngine.Cap*9/10).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
   // An old social report, or one with a gap, says nothing about who was cited.
   bool heard;lock(socialLock)heard=socialNow!=null&&!socialNow.Gap&&now-socialNow.Time<=TimeSpan.FromSeconds(90)&&!j7.Silent(now)&&!socialMemory.Gap(now.AddMinutes(-60),now,J7Feed.Source);
   rivalGroups=RivalEngine.Groups(rivalTracks.Values,heard?RivalTalk.Of(socialNow):null,now);rivalTime=now;RecordRivals();StartRivalCases(now);
  }
  // One line for each change of what is known about a contract inside its group. data_utc is when the program knew it.
  void RecordRivals(){
   foreach(var g in rivalGroups)foreach(var r in g.Rows){var t=r.Track;string key=g.Term+"|"+t.Key,state=r.Role+"|"+r.State+"|"+r.Cited+"|"+r.Leader+"|"+string.Join(";",r.Coordination),old;if(rivalSaid.TryGetValue(key,out old)&&old==state)continue;
    if(DiagnosticsLog.Write("concorrentes","avaliado_utc,versao,nome_comparado,ca,par,dex,contratos,com_liquidez,papel,situacao,lider_liquidez,pool_criado_utc,visto_utc,cotacao_utc,mc,liquidez,liquidez_pico,volume_5m,compras,vendas,holders,holders_primeiro,destinatarios_amostra,top_pct,criador_pct,citado,assunto_social,participacao_mc_pct,participacao_mc_30m_antes_pct,indicios_imitacao,indicios_coordenacao,evidencias,faltam",
      g.Time,RivalEngine.Version,g.Term,t.Address,t.Pair,t.Dex,g.Rows.Select(x=>x.Track.Address).Distinct(StringComparer.OrdinalIgnoreCase).Count(),g.Live,r.Role,r.State,r.Leader,t.Created,t.FirstSeen,t.LastQuote,t.MC,t.Liquidity,t.PeakLiquidity,t.Volume,t.Buys,t.Sells,t.Holders,t.FirstHolders,t.Recipients,t.Top,t.Dev,r.Cited.HasValue?(object)r.Cited.Value:"sem cobertura social",g.Narrative,r.Share,r.ShareBefore,string.Join("; ",r.Signs),string.Join("; ",r.Coordination),r.Known+" de "+RivalEngine.Evidence,string.Join("; ",r.Missing)))rivalSaid[key]=state;}
   if(rivalSaid.Count>20000)rivalSaid.Clear();
  }
  // A case opens when two or more contracts of the same name can be priced at the same moment, so that the race starts together.
  void StartRivalCases(DateTime now){
   if(rivalFault||storageFault)return;var busy=new HashSet<string>(rivalCases.Where(c=>!c.Complete).SelectMany(c=>c.Entries).Select(e=>ObservationResearch.Key(e.Study.Address,e.Study.Pair,e.Study.Dex)),StringComparer.OrdinalIgnoreCase);
   var open=new HashSet<string>(rivalCases.Where(c=>!c.Complete||now-c.Started<TimeSpan.FromMinutes(130)).Select(c=>c.Term),StringComparer.Ordinal);rivalNoRoom=0;bool changed=false;
   foreach(var g in rivalGroups){
    if(open.Contains(g.Term))continue;
    // One pool for each contract: the one with more liquidity.
    var ready=g.Rows.Where(r=>{Token t;return !r.Track.Collapsed&&!r.Track.LowAt.HasValue&&r.Track.Liquidity>=RivalFloor&&tokens.TryGetValue(r.Track.Address,out t)&&ObservationResearch.Key(t)==r.Track.Key&&SocialQuote(t);}).ToList();var pick=RivalEngine.Choose(ready,RivalPerCase);
    if(pick.Count<2||pick.Any(r=>busy.Contains(r.Track.Key)))continue;
    if(busy.Count+pick.Count>RivalSlots){rivalNoRoom++;continue;}
    var c=new RivalCase{Id=Guid.NewGuid().ToString("N"),Term=g.Term,Version=RivalEngine.Version,Started=now,Members=g.Rows.Select(r=>r.Track.Address).Distinct(StringComparer.OrdinalIgnoreCase).Count(),Live=g.Live,LeftOut=ready.Count-pick.Count};
    foreach(var r in pick){var s=ShadowStudy.Start("Concorrentes",tokens[r.Track.Address],"Mesmo nome: "+g.Term,RivalEngine.Version,(double)amount.Value,(double)gas.Value,(double)fee.Value,(double)slip.Value,(double)autoTP.Value,(double)autoSL.Value,now);var e=RivalEntry.Of(r,s);c.Entries.Add(e);busy.Add(r.Track.Key);WriteRival(c,e,"Inicio");}
    rivalCases.Add(c);open.Add(g.Term);changed=true;
   }
   if(changed)SaveRivals();
  }
  async Task AdvanceRivals(){
   var now=DateTime.UtcNow;var active=rivalCases.Where(c=>!c.Complete).SelectMany(c=>c.Entries.Where(e=>!e.Complete).Select(e=>new{C=c,E=e})).ToList();if(active.Count==0)return;
   var asked=active.Where(x=>now-x.E.Study.LastAttempt>=TimeSpan.FromSeconds(30)).ToList();var batch=new QuoteBatch();
   if(asked.Count>0){foreach(var x in asked)x.E.Study.LastAttempt=now;var ids=asked.Select(x=>x.E.Study.Address).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();batch=await Task.Run(()=>PublicApi.FetchQuoteBatch(ids));if(closing)return;now=DateTime.UtcNow;}
   var good=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase);foreach(var t in batch.Rows.Concat(batch.Empty).OrderBy(t=>t.Seen))if(Measurable(t,"Estudo de concorrentes"))good[ObservationResearch.Key(t)]=t;
   foreach(var x in asked){Token t;var s=x.E.Study;if(batch.Failed.Contains(s.Address)||!good.TryGetValue(ObservationResearch.Key(s.Address,s.Pair,s.Dex),out t))x.E.Take(null,null,DateTime.MinValue,now);else x.E.Take(ObservationResearch.MarketQuote(t)?t:null,t.Liquidity,t.Seen,now);if(x.E.Complete)WriteRival(x.C,x.E,"Concluido");}
  }
  static void WriteRival(RivalCase c,RivalEntry e,string what){
   var a=e.Study;Func<string,object> raw=k=>{double? x;return a.Raw.TryGetValue(k,out x)?(object)x:null;},net=k=>{double? x;return a.Net.TryGetValue(k,out x)?(object)x:null;},fate=k=>{string x;return e.Fate.TryGetValue(k,out x)?x:null;},quality=k=>{string x;return a.Quality.TryGetValue(k,out x)?x:null;};
   DiagnosticsLog.Write("concorrentes_estudos","evento,caso,versao,nome_comparado,contratos,com_liquidez,fora_do_caso,ca,par,dex,papel,lider_liquidez,citado,bloqueado,pool_criado_utc,inicio_utc,preco_inicial,mc,liquidez,volume_5m,compras,vendas,holders,destinatarios_amostra,top_pct,participacao_mc_pct,evidencias,indicios_imitacao,indicios_coordenacao,bruto_30m,liquido_30m,qualidade_30m,destino_30m,bruto_60m,liquido_60m,qualidade_60m,destino_60m,bruto_120m,liquido_120m,qualidade_120m,destino_120m,lacunas",
    what,c.Id,c.Version,c.Term,c.Members,c.Live,c.LeftOut,a.Address,a.Pair,a.Dex,e.Role,e.Leader,e.Cited.HasValue?(object)e.Cited.Value:"sem cobertura social",e.Blocked,e.Created,a.Started,a.Entry,e.MC,e.Liquidity,e.Volume,e.Buys,e.Sells,e.Holders,e.Recipients,e.Top,e.Share,e.Known+" de "+RivalEngine.Evidence,e.Signs,e.Coordination,raw("30"),net("30"),quality("30"),fate("30"),raw("60"),net("60"),quality("60"),fate("60"),raw("120"),net("120"),quality("120"),fate("120"),a.Gap);
  }
  void SaveRivals(){
   if(rivalFault||!rivalReady||rivalTracks.Count==0&&rivalCases.Count==0)return;if(rivalCases.Count>800)rivalCases=rivalCases.Where(c=>!c.Complete).Concat(rivalCases.Where(c=>c.Complete).OrderByDescending(c=>c.Started).Take(600)).OrderBy(c=>c.Started).ToList();
   try{using(ui.Step("Gravacao dos concorrentes"))Atomic(RivalFile(),js.Serialize(new RivalSave{Tracks=rivalTracks.Values.ToList(),Cases=rivalCases}));rivalSaved=DateTime.UtcNow;}catch(Exception e){rivalSaved=DateTime.UtcNow;rivalIssue="Estudo de concorrentes não gravado: "+e.GetType().Name;}
  }

  // ---- Page
  static readonly string[] RivalTabs={"Concorrentes","Disputas"};Grid rivalGrid,rivalRows,rivalTable;RichTextBox rivalDetail;Label rivalNote,rivalResultNote;
  Control[] RivalPages(){
   rivalGrid=G("Nome igual","Contratos","Com liquidez","Sem liquidez","Primeiro conhecido","Maior liquidez","Assunto social").Widths(120,70,85,85,130,130,150).Right(1,2,3);rivalGrid.Empty="Nenhum nome repetido entre os contratos vistos nas últimas 48 horas.";
   rivalGrid.SelectionChanged+=delegate{var g=PickedRivals();if(g!=null&&g.Term!=rivalPicked){rivalPicked=g.Term;RenderRivalDetail();}};
   rivalRows=G("Contrato","Papel","Situação","Pool","MC","Liquidez","Do pico","Fatia do MC","Holders","Citado","Evidências").Widths(110,130,145,65,75,75,65,85,65,60,75).Right(4,5,6,7,8);rivalRows.Empty="Selecione um nome.";
   rivalRows.SelectionChanged+=delegate{RenderRivalReason();};rivalRows.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex<0)return;Token t;if(tokens.TryGetValue(Convert.ToString(rivalRows.Rows[e.RowIndex].Tag).Split('|')[0],out t)){Choose(t);Go("Investigador");}else Notify("Este contrato não está no radar","newspaper",Theme.Amber,false);};
   rivalDetail=R();rivalNote=L("");var main=new Deck(true,8);main.Add(Frame(rivalGrid),1,120).Add(Frame(rivalRows),1.2,130).Add(Frame(rivalDetail,8),.8,90);
   rivalTable=G("Evidência no início","Casos","Sem dados","Inconclusivos","Este com liquidez","Outros com liquidez","Este na frente","Ao acaso","Leitura").Widths(170,60,75,90,130,120,115,70,190).Right(1,2,3,4,5,6,7);rivalTable.Fixed=true;rivalTable.Empty="Nenhum caso concluído.";rivalResultNote=L("");
   return new Control[]{Stack(main,Strip(rivalNote)),Stack(Frame(rivalTable),Strip(rivalResultNote))};
  }
  RivalGroup PickedRivals(){if(rivalGrid==null||rivalGrid.Rows.Count==0)return null;string id=Convert.ToString((rivalGrid.SelectedRows.Count==0?rivalGrid.Rows[0]:rivalGrid.SelectedRows[0]).Tag);return rivalGroups.FirstOrDefault(g=>g.Term==id);}
  void RenderRivals(){
   if(rivalGrid==null||closing||!Showing("Narrativas"))return;int tab=narrativePages.Index-3-SocialTabs.Length;
   if(tab==0){
    rivalNote.Text="Shadow, só observação: nada aqui muda as compras. O nome igual diz quem comparar, não prova a mesma origem."+(rivalIssue==null?"":" "+rivalIssue+".");
    rivalGrid.Sync(rivalGroups.Take(300).Select(g=>{var first=g.Rows.FirstOrDefault(r=>r.Order==RivalEngine.First);var top=g.Rows.FirstOrDefault(r=>r.Leader);return new GridRow(g.Term,g.Name,g.Rows.Select(r=>r.Track.Address).Distinct(StringComparer.OrdinalIgnoreCase).Count(),g.Live,g.Fallen,first==null?"Ordem indefinida":Fmt.Short(first.Track.Address),top==null?Fmt.None:Fmt.Short(top.Track.Address),g.Narrative??Fmt.None).Tint(3,g.Fallen>0?Theme.Red:Theme.Text3);}).ToArray());RenderRivalDetail();
   }else if(tab==1){
    var now=DateTime.UtcNow;rivalTable.Sync(rivalCases.Count==0?new GridRow[0]:RivalResults.Of(rivalCases,60,now).Select(x=>new GridRow(x.Evidence,x.Evidence,x.Cases,x.Missing,x.Inconclusive,Fmt.Pct(x.Lasted,0),Fmt.Pct(x.OthersLasted,0),Fmt.Pct(x.Ahead,0),Fmt.Pct(x.Chance,0),x.Verdict)).ToArray());
    rivalResultNote.Text="Shadow, 60 min depois do início, versão "+RivalEngine.Version+". "+rivalCases.Count+" casos, "+rivalCases.Count(c=>!c.Complete)+" abertos"+(rivalNoRoom>0?", "+rivalNoRoom+" sem vaga":"")+". Cada caso compara só contratos do mesmo nome no mesmo momento."+(rivalFault?" Arquivo com problema; novos casos suspensos.":"");
   }
  }
  void RenderRivalDetail(){
   var g=PickedRivals();if(g==null){rivalRows.Sync(new GridRow[0]);SetText(rivalDetail,"Selecione um nome.");return;}
   rivalRows.Sync(g.Rows.Select(r=>{var t=r.Track;return new GridRow(t.Address+"|"+t.Pair,Fmt.Short(t.Address),r.Role,r.State==""?t.Fresh(g.Time)?"Com cotação":"Sem cotação recente":t.Collapsed?"Queda de liquidez":r.State,t.Created.HasValue?Fmt.Ago(t.Created.Value):Fmt.None,Fmt.Usd(t.MC),Fmt.Usd(t.Liquidity),Fmt.Pct(r.Kept,0),Fmt.Pct(r.Share,0),t.Holders.HasValue?Fmt.Count(t.Holders):Fmt.None,r.Cited.HasValue?r.Cited.Value?"Sim":"Não":Fmt.None,r.Known+"/"+RivalEngine.Evidence)
     .Tip(0,t.Address+"\nPool "+t.Pair).Tip(1,r.Why).Tip(9,r.Cited.HasValue?null:"Sem cobertura social: não se sabe se foi citado").Tip(10,r.Missing.Count==0?"Completas":"Faltam: "+string.Join(", ",r.Missing)).Tint(1,r.Role==RivalEngine.Copy?Theme.Amber:Theme.Text2).Tint(2,t.Collapsed?Theme.Red:Theme.Text2);}).ToArray());RenderRivalReason();
  }
  void RenderRivalReason(){
   var g=PickedRivals();if(g==null)return;string id=rivalRows.Rows.Count==0?null:Convert.ToString((rivalRows.SelectedRows.Count==0?rivalRows.Rows[0]:rivalRows.SelectedRows[0]).Tag);var r=g.Rows.FirstOrDefault(x=>x.Track.Address+"|"+x.Track.Pair==id);if(r==null){SetText(rivalDetail,"Selecione um contrato.");return;}var t=r.Track;
   var b=new StringBuilder();b.AppendLine(t.Address).AppendLine(r.Role+". "+r.Why).AppendLine();b.AppendLine("Indícios de coordenação: "+(r.Coordination.Count==0?t.Creator==null?"nenhum encontrado; o criador não é conhecido":"nenhum encontrado":string.Join("; ",r.Coordination))+".");
   b.AppendLine("Holders: "+(!t.Holders.HasValue?"sem dados":Fmt.Count(t.FirstHolders)+" às "+Clock(t.FirstHoldersAt)+", "+Fmt.Count(t.Holders)+" às "+Clock(t.HoldersAt))+".  Carteiras que receberam o token na amostra: "+(t.Recipients.HasValue?Fmt.Count(t.Recipients)+" às "+Clock(t.ChainAt):"sem dados")+".");
   b.AppendLine("Top 10: "+(t.Top.HasValue?Fmt.Pct(t.Top,0):"sem dados")+".  Compras e vendas em 5 min: "+(t.Buys.HasValue&&t.Sells.HasValue?Fmt.Count(t.Buys)+" e "+Fmt.Count(t.Sells):"sem dados")+".");
   b.AppendLine("Liquidez: "+Fmt.Usd(t.FirstLiquidity)+" quando visto, pico de "+Fmt.Usd(t.PeakLiquidity)+", "+Fmt.Usd(t.Liquidity)+" na última leitura.  Fatia do MC 30 min antes: "+(r.ShareBefore.HasValue?Fmt.Pct(r.ShareBefore,0):"sem dados")+".");
   b.Append(r.Missing.Count==0?"Todas as evidências disponíveis.":"Sem dados de: "+string.Join(", ",r.Missing)+".");SetText(rivalDetail,b.ToString());
  }
 }
}
