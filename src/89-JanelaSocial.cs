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
 // Sections of the page Narrativas that show the social observation. Nothing here changes the agent.
 public partial class MainForm {
  static readonly string[] SocialTabs={"Social (Shadow)","Contas e eventos","Desempenho social","Conexão J7"};
  Grid socialGrid,socialLinks,socialEvents,socialAccounts,socialPerformance;RichTextBox socialDetail,socialStatus;Label socialNote,socialResultNote;TextField socialAccess;ActionButton socialConnect;string socialPicked;
  Control[] SocialPages(){
   socialGrid=G("Assunto","Estágio","Autores 15 min","15 min antes","Autores 1 h","Menções 1 h","Cresc. 15 min","Alcance","Qualidade","Tokens","Início").Widths(150,95,70,70,70,70,75,70,115,55,80).Right(2,3,4,5,6,7,9);socialGrid.Empty="Nenhum assunto com publicações recebidas. Sem uma conexão social, só as notícias RSS entram aqui.";
   socialGrid.SelectionChanged+=delegate{var n=PickedNarrative();if(n!=null&&n.Id!=socialPicked){socialPicked=n.Id;RenderNarrativeDetail();}};
   socialLinks=G("Token","Relação","Papel","Pool","Liquidez","Atividade").Widths(85,135,125,70,75,75).Right(4);socialLinks.Empty="Nenhum token relacionado ao assunto selecionado.";
   socialLinks.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex<0)return;Token t;if(tokens.TryGetValue(Convert.ToString(socialLinks.Rows[e.RowIndex].Tag),out t)){Choose(t);Go("Investigador");}else Notify("Este contrato não está no radar","newspaper",Theme.Amber,false);};
   socialDetail=R();socialNote=L("");var lower=new Deck(false,8);lower.Add(Frame(socialLinks),1.7,300).Add(Frame(socialDetail,8),1,240);var main=new Deck(true,8);main.Add(Frame(socialGrid),1.2,140).Add(lower,1,140);
   socialEvents=G("Hora","Conta","Motivo","Publicação").Widths(60,90,180,420);socialEvents.Empty="Nenhum acontecimento relevante nas últimas 6 horas.";
   socialAccounts=G("Conta","Rede","Seguidores","Publicações 24 h","Abriu assuntos","Contratos citados","Suspeitas","30 min depois (líquido)","Amostra").Widths(110,80,75,85,85,95,70,120,150).Right(2,3,4,5,6,7);socialAccounts.Empty="Nenhuma conta recebida nas últimas 24 horas.";
   var people=new Deck(true,8);people.Add(Frame(socialEvents),1,120).Add(Frame(socialAccounts),1,120);
   socialPerformance=G("Grupo","Iniciados","Concluídos","Com preço","Mediana bruta","Média líquida","Líquido positivo","Leitura").Widths(170,70,75,70,90,90,95,190).Right(1,2,3,4,5,6);socialPerformance.Fixed=true;socialPerformance.Empty="Nenhum estudo social iniciado.";socialResultNote=L("");
   socialStatus=R();socialAccess=new TextField(320,"Código de acesso (JWT) do J7");socialAccess.Box.UseSystemPasswordChar=true;socialAccess.Box.MaxLength=8192;
   socialConnect=B("Conectar",ConnectJ7,Tone.Primary);var off=B("Desconectar",delegate{j7.Stop();RenderSocial();});
   return new Control[]{Stack(main,Strip(socialNote)),Stack(people,Strip(L("Seguidores e verificação são os informados pela fonte. A idade das contas não é informada."))),Stack(Frame(socialPerformance),Strip(socialResultNote)),Stack(Frame(socialStatus,8),Strip(socialAccess,socialConnect,off))};
  }
  void ConnectJ7(){
   if(j7==null||!socialReady){Notify("O histórico social ainda está sendo lido","newspaper",Theme.Amber,false);return;}string access=socialAccess.Text.Trim();if(access.Length==0){Notify("Cole o código de acesso do J7","newspaper",Theme.Amber,false);return;}
   if(!Confirm("O programa vai receber as publicações do J7 Tracker com este código. Ele vale 12 horas, fica só na memória e some ao fechar o programa.\n\nO mesmo código também é aceito pela API de lançamento de tokens do J7. Use uma conta sem carteiras cadastradas. O programa não tem função para operar no J7.","Conexão com o J7 Tracker","Conectar"))return;
   socialAccess.Text="";j7.Start(access);RenderSocial();
  }
  Narrative PickedNarrative(){if(socialNow==null||socialGrid==null||socialGrid.SelectedRows.Count==0)return null;string id=Convert.ToString(socialGrid.SelectedRows[0].Tag);return socialNow.Narratives.FirstOrDefault(n=>n.Id==id);}
  static Color StageTint(string stage){return stage==SocialEngine.Accelerating?Theme.Green:stage==SocialEngine.Emerging?Theme.Cyan:stage==SocialEngine.Established?Theme.BlueText:stage==SocialEngine.Saturated?Theme.Amber:stage==SocialEngine.Fading?Theme.Red:Theme.Text3;}
  static string Clock(DateTime utc){return utc.ToLocalTime().ToString("HH:mm",CultureInfo.InvariantCulture);}

  void RenderSocial(){
   if(socialGrid==null||closing||!Showing("Narrativas"))return;int tab=narrativePages.Index;var r=socialNow;
   if(tab==3){
    socialNote.Text="Só observação: nada aqui muda as compras. "+(j7==null||j7.State==J7State.Off?"J7 desligado":J7Text(j7.State))+". "+(r==null?"Aguardando a primeira avaliação.":r.Posts+" publicações em 24 h, avaliadas às "+Clock(r.Time)+". As contagens valem só para as contas que a fonte acompanha.");
    if(r==null)return;
    socialGrid.Sync(r.Narratives.Select(n=>{var g=Narrative.Growth(n.M15,n.P15);return new GridRow(n.Id,n.Name,n.Stage,n.A15,n.B15,n.A60,n.M60,g.HasValue?Fmt.Change(g):n.M15>0?"novo":Fmt.None,(n.ReachPartial&&n.Reach>0?"≥ ":"")+(n.Reach>0?Fmt.Count(n.Reach):Fmt.None),n.Quality,n.Tokens.Count,Clock(n.First)).Tint(1,StageTint(n.Stage)).Tint(8,n.Quality==SocialEngine.Artificial?Theme.Red:n.Quality==SocialEngine.Mixed?Theme.Amber:Theme.Text2).Tip(1,n.StageReason).Tip(8,n.QualityReason).Key(10,n.First.Ticks);}).ToArray());
    RenderNarrativeDetail();
   }else if(tab==4){
    if(r==null)return;socialEvents.Sync(r.Events.Select(e=>new GridRow(e.Key,Clock(e.When),"@"+e.Handle,e.Why,Regex.Replace(e.Text??"",@"\s+"," ")).Key(0,e.When.Ticks).Tip(3,e.Text)).ToArray());
    var now=DateTime.UtcNow;var byFirst=socialStudies.Where(s=>!s.Control&&s.FirstHandle!=null).GroupBy(s=>s.FirstHandle).ToDictionary(g=>g.Key,g=>SocialResults.Of(g.Key,g,30,now));
    socialAccounts.Sync(r.Accounts.Select(a=>{SocialResults.Row p;byFirst.TryGetValue(a.Handle,out p);return new GridRow(a.Author,"@"+a.Handle,a.Platform,Fmt.Count(a.Followers),a.Posts,a.Firsts,a.Contracts,a.Suspects,p==null?Fmt.None:Fmt.Change(p.MeanNet),p==null?"Sem estudos":p.Verdict);}).ToArray());
   }else if(tab==5){
    var now=DateTime.UtcNow;var rows=new List<SocialResults.Row>();var real=socialStudies.Where(s=>!s.Control&&s.Version==SocialEngine.Version).ToList();
    if(socialStudies.Count>0){rows.Add(SocialResults.Of("Com narrativa",real,30,now));rows.Add(SocialResults.Of("Controle, sem narrativa",socialStudies.Where(s=>s.Control&&s.Version==SocialEngine.Version),30,now));
     foreach(var g in real.GroupBy(s=>"Estágio: "+s.Stage).Concat(real.GroupBy(s=>"Relação: "+s.Evidence)).Concat(real.GroupBy(s=>"Papel: "+s.Role)).Concat(real.GroupBy(s=>"Qualidade: "+s.Quality)).OrderBy(g=>g.Key,StringComparer.Ordinal).Concat(real.GroupBy(s=>"Assunto: "+s.Name).OrderByDescending(g=>g.Count()).Take(40)))rows.Add(SocialResults.Of(g.Key,g,30,now));}
    socialPerformance.Sync(rows.Select(x=>new GridRow(x.Group,x.Group,x.Started,x.Done,x.Priced,Fmt.Change(x.MedianRaw),Fmt.Change(x.MeanNet),Fmt.Pct(x.Positive,0),x.Verdict)).ToArray());
    socialResultNote.Text="Preço 30 min depois de o token ser ligado ao assunto, versão "+SocialEngine.Version+". Compare sempre com o controle: um token de tamanho parecido, sem narrativa, no mesmo momento."+(socialStudiesFault?" Arquivo de estudos com problema; novos estudos suspensos.":"");
   }else if(tab==6)SetText(socialStatus,SocialStatusText());
  }
  static string J7Text(J7State s){return s==J7State.On?"J7 conectado":s==J7State.Connecting?"J7 conectando":s==J7State.Waiting?"J7 sem conexão, nova tentativa marcada":s==J7State.SourceDown?"J7 sem receber do X":s==J7State.Refused?"J7 recusou o acesso":"J7 desligado";}
  void RenderNarrativeDetail(){
   var n=PickedNarrative();if(n==null){socialLinks.Sync(new GridRow[0]);SetText(socialDetail,"Selecione um assunto.");return;}var now=DateTime.UtcNow;
   socialLinks.Sync(n.Tokens.Select(l=>{var t=l.Token;bool? follows=t==null?null:t.Follows(now);return new GridRow(l.Address,t==null||string.IsNullOrEmpty(t.Symbol)?Fmt.Short(l.Address):t.Symbol,l.Evidence,l.Role,t==null||!t.Created.HasValue?Fmt.None:Fmt.Ago(t.Created.Value),t==null?Fmt.None:Fmt.Usd(t.Liquidity),follows.HasValue?follows.Value?"Acompanha":"Não reage":"Sem dados").Tip(0,l.Address).Tip(1,l.Evidence).Tip(2,l.RoleReason).Tip(5,"Acompanha: volume subindo e mais compras do que vendas, com cotação de até 2 minutos").Tint(2,l.Role=="Possível original"?Theme.Green:l.Role=="Possível cópia"?Theme.Amber:Theme.Text2);}).ToArray());
   var b=new StringBuilder();b.AppendLine(n.Name+"  ·  "+n.Stage).AppendLine(n.StageReason).AppendLine().AppendLine("Qualidade: "+n.Quality).AppendLine(n.QualityReason).AppendLine();
   b.AppendLine("24 h: "+n.Mentions+" menções de "+n.Authors+" autores, "+n.Amplifications+" repostagens, "+n.Suspects+" suspeitas");b.AppendLine("5 min: "+n.M5+" (antes "+n.P5+")   15 min: "+n.M15+" (antes "+n.P15+")   60 min: "+n.M60+" (antes "+n.P60+")").AppendLine();
   foreach(var l in n.Tokens.Take(6))b.AppendLine((l.Token==null?Fmt.Short(l.Address):l.Token.Symbol)+": "+l.Role+". "+l.RoleReason+".");if(n.Tokens.Count>0)b.AppendLine();
   b.AppendLine("Termos: "+string.Join(", ",n.Terms.Take(12))).AppendLine().AppendLine("Primeiras publicações recebidas");foreach(var p in n.Posts.Take(6))b.AppendLine().AppendLine(Clock(p.When)+"  @"+p.Handle+(p.Followers.HasValue?"  "+Fmt.Count(p.Followers)+" seguidores":"")+(p.Deleted.HasValue?"  (apagada)":"")).AppendLine("recebida "+p.Received.ToLocalTime().ToString("HH:mm:ss",CultureInfo.InvariantCulture)+(p.Backlog?", do histórico enviado ao conectar":"")).AppendLine(p.Text.Length>280?p.Text.Substring(0,280)+"…":p.Text);
   b.AppendLine().Append("Estágio, qualidade e papel dos tokens são estimativas, não prova.");SetText(socialDetail,b.ToString());
  }
  string SocialStatusText(){
   var b=new StringBuilder();if(j7==null)return "Conexão ainda não preparada.";
   b.AppendLine(J7Text(j7.State)).AppendLine(j7.Detail+(j7.State==J7State.Off?"":", desde "+Clock(j7.Since))).AppendLine();
   if(j7.State!=J7State.Off){b.AppendLine("Última mensagem     "+Fmt.Ago(j7.LastMessage));b.AppendLine("Acesso válido até    "+(j7.Expires.HasValue?j7.Expires.Value.ToLocalTime().ToString("dd/MM HH:mm",CultureInfo.InvariantCulture):"não informado"));b.AppendLine("Tentativas           "+j7.Attempts+", reconexões "+j7.Reconnections);b.AppendLine("Mensagens            "+j7.Messages+", ilegíveis "+j7.Malformed).AppendLine();}
   lock(socialLock){var m=socialMemory;b.AppendLine("Publicações na memória   "+m.Posts.Count+(m.Dropped>0?", "+m.Dropped+" descartadas pelo limite de "+SocialMemory.Cap:""));b.AppendLine("Nesta sessão             "+m.Received+" recebidas, "+m.Updates+" atualizações, "+m.Duplicates+" repetidas, "+m.Deletions+" apagadas");
    b.AppendLine("Registro local           "+(socialJournal.Issue??socialJournal.Written+" linhas gravadas"+(socialJournal.Lost>0?", "+socialJournal.Lost+" perdidas":"")));if(socialUnknown.Count>0)b.AppendLine("Eventos desconhecidos    "+string.Join(", ",socialUnknown.Select(x=>x.Key+" ("+x.Value+")")));}
   if(socialIssue!=null)b.AppendLine(socialIssue);
   b.AppendLine().AppendLine("Como conseguir o acesso").AppendLine("O J7 Tracker entrega contas pelo servidor dele no Discord. O código de acesso (JWT) vale 12 horas e precisa ser colado de novo depois disso.");
   b.AppendLine().AppendLine("Cuidados").AppendLine("O mesmo código serve para a API de lançamento de tokens do J7. Use uma conta sem carteiras cadastradas e nunca cole aqui uma chave de carteira. O programa só recebe publicações: não há função de compra, venda ou lançamento no J7.");
   b.AppendLine().Append("Documentação: https://docs.j7tracker.io/docs/feed");return b.ToString();
  }
 }
}
