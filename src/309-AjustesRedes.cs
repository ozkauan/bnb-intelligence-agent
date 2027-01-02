using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
namespace BNBIntelligence {
 public partial class MainForm {
  Sections settingsScopes;
  NetSheet settingsComparison;
  static readonly string[] localChecks={StudiesP1.Cases,StudiesP1.Prices,StudiesP1.Discovery};
  static readonly string[] sharedChecks={StudiesP2.Review,StudiesP2.After,StudiesP2.Ideas};
  static readonly string[] observers={StudiesP1.Bsc,StudiesP1.Solana,StudiesP1.Ethereum};
  void ChooseSettings(){
   if(settingsScopes==null)return;
   foreach(var sync in prefSync)sync();
   settingsScopes.Index=Array.IndexOf(NetScope.Keys,NetScope.Shown);
   settingsScopes.Page.Refresh();
  }
  SettingRow StudyRow(string key){
   var d=Studies.Find(key);
   return new SettingRow(d.Title,d.Note+(d.Asks?" Consulta a rede.":""),
    PrefToggle(d.Title,()=>Studies.On(key),on=>{Prefs.Studies[key]=on;Studies.Use(Prefs.Studies);}));
  }
  SettingGroup SharedReport(){
   return new SettingGroup("Análise nas três redes","Opções gerais. A análise usa amostras separadas por rede.",
    sharedChecks.Select(k=>new SettingRow(Studies.Find(k).Title,()=>Studies.On(k)?"Ativada no aplicativo":"Desativada no aplicativo",
     B("Editar em Geral",()=>settingsScopes.Index=0))).ToArray());
  }
  SettingsPage RemoteOptions(string chain,string observer){
   Func<DeskWork> desk=()=>desks.First(d=>!d.Old&&d.Trader.Chain==chain);
   var ops=new SettingGroup("Agente em Paper Mode","Ao desligar, novas compras param. Posições abertas continuam acompanhadas.",
    new SettingRow("Auto Paper", "Compras e vendas simuladas. Consulta a rede.",AutoToggle(chain)),
    new SettingRow("Regras e limites",()=> "Entrada "+Fmt.Money(desk().Trader.Rules.Entry)+" · uma alteração inicia outra amostra.",
     B("Editar regras",()=>DeskEdit(desk()),Tone.Quiet,"sliders-horizontal")),
    new SettingRow("Limites por perfil","Liquidez, volume, oportunidade, market cap e idade do pool.",B("Editar perfis",()=>DeskLimits(desk()),Tone.Quiet,"filter")));
   var reading=new SettingGroup("Estudo de cobertura","Essa observação experimental é independente do scanner de operação.",
    StudyRow(observer),new SettingRow("Última avaliação",()=>Cap(DeskState(desk(),desk().Trader.View()))));
   return new SettingsPage(new[]{ops},new[]{reading},new[]{SharedReport()});
  }
  Control SettingsScopes(SettingGroup lists,SettingGroup motion,SettingGroup data,SettingGroup agent,Grid keys){
   var global=new SettingGroup("Análise nas três redes","A mesma preferência vale para BNB Chain, Solana e Ethereum.",sharedChecks.Select(StudyRow).ToArray());
   var opt=new SettingGroup("Coleta e diagnóstico","Revisão opcional. Nenhum estudo é ativado ao abrir a tela.",
    new SettingRow("Medições locais","BNB Chain · diagnóstico, qualidade das cotações e tempos do scanner.",B("Revisar",ReviewChecks,Tone.Quiet,"sliders-horizontal")),
    new SettingRow("Observação experimental","Escolha as redes. Cada uma utiliza sua própria cota de consultas.",B("Escolher redes",ReviewObservers)));
   settingsPage=new SettingsPage(new[]{lists,motion},new[]{data,opt},new[]{global});
   var bnbStudies=new SettingGroup("Segurança e dados","Estudos da BNB Chain. Consultas adicionais exigem acesso experimental.",Studies.Round("").Select(d=>StudyRow(d.Key)).ToArray());
   var trials=new SettingGroup("Experimentos","Acompanhe no Laboratório.",Studies.Round("P1").Where(d=>!observers.Contains(d.Key)||d.Key==StudiesP1.Bsc).Select(d=>StudyRow(d.Key)).ToArray());
   var bnb=new SettingsPage(new[]{agent,SharedReport()},new[]{bnbStudies},new[]{trials});
   settingsComparison=new NetSheet{Main=G("Regra","BNB Chain","Solana","Ethereum").Widths(270,190,190,190),Low=G("Rede","Carteira","Capital de referência","Amostra").Widths(120,200,140,200),Said=Note(""),Figures=new FigureStrip(132),Text=R()};
   var compare=Stack(new Deck(true,8).Add(Frame(settingsComparison.Main),3,175).Add(Frame(settingsComparison.Low),1,110),settingsComparison.Figures,Strip(settingsComparison.Said));
   settingsScopes=new Sections(new[]{"Geral","BNB Chain","Solana","Ethereum","Atalhos","Comparar redes"},
    settingsPage,bnb,RemoteOptions(Chains.Solana,StudiesP1.Solana),RemoteOptions(Chains.Ethereum,StudiesP1.Ethereum),Frame(keys),compare);
   var message=Note("");
   settingsScopes.Changed=i=>{
    message.Text=i==0?"Preferências gerais deste computador · todas as redes":i>3?"Somente leitura":"As alterações aqui afetam apenas a "+settingsScopes.Current+".";
    if(i==5&&desks!=null)SheetRules(settingsComparison,WalletSnapshot(true));
    settingsScopes.Page.Refresh();
   };
   settingsScopes.Changed(0);
   return Stack(settingsScopes,Page("Configurações",new Control[]{message},null));
  }
  void ReviewChecks(){ReviewStudyOptions(localChecks,false);}
  void ReviewObservers(){ReviewStudyOptions(observers,true);}
  void ReviewStudyOptions(string[] keys,bool network){
   using(var modal=new Form{Text=network?"Observação experimental por rede":"Coleta e diagnóstico · BNB Chain",BackColor=Theme.Bg,Width=Theme.S(555),Height=Theme.S(340),ShowInTaskbar=false,StartPosition=FormStartPosition.CenterParent}){
    var rows=new List<SettingRow>();var boxes=new List<CheckBox>();
    foreach(string key in keys){
     var d=Studies.Find(key);var box=Option(Studies.On(key));boxes.Add(box);
     rows.Add(new SettingRow(d.Title,d.Asks?"Consulta a rede. Não liga o Auto Paper.":d.Note,new Toggle(d.Title,box)));
    }
    var panel=new SettingsPage(new[]{new SettingGroup("Escolha as alterações","Somente opções modificadas serão gravadas.",rows.ToArray())});
    var review=B("Revisar alterações",()=>{
     var changes=keys.Select((k,i)=>new{Key=k,On=boxes[i].Checked}).Where(x=>x.On!=Studies.On(x.Key)).ToArray();
     if(changes.Length==0){modal.Close();return;}
     string note=string.Join("\r\n",changes.Select(x=>Studies.Find(x.Key).Title+(x.On?" · desligado → ligado":" · ligado → desligado")));
     if(!Confirm(note+(network?"\r\nOs observadores ligados consomem cota da rede.":"\r\nApenas BNB Chain. Sem novas consultas."),"Aplicar preferências?","Aplicar"))return;
     var previous=new Dictionary<string,bool>(Prefs.Studies);
     foreach(var c in changes)Prefs.Studies[c.Key]=c.On;
     try{
      if(prefsBroken)throw new InvalidOperationException("Recupere as preferências antes de salvar.");
      Atomic(PrefsPath(),js.Serialize(Prefs));
     }catch(Exception e){Prefs.Studies=previous;Say(e.Message,"Não foi possível gravar");return;}
     Studies.Use(Prefs.Studies);foreach(var refresh in prefSync)refresh();modal.Close();
    },Tone.Primary);
    modal.Controls.Add(Stack(panel,Strip(review,B("Cancelar",()=>modal.Close()))));modal.ShowDialog(this);
   }
  }
 }
}
