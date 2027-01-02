using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // This screen reads the same rules that the network's engine uses. It never
  // changes a rule on navigation. Edits go through the existing scoped dialogs.
  DeskWork ActiveDesk(string chain){return desks==null?null:desks.FirstOrDefault(w=>!w.Old&&w.Trader.Chain==chain);}
  string RemoteRule(string chain,Func<NetRules,string> text){var w=ActiveDesk(chain);return w==null?Fmt.None:text(w.Trader.Rules);}
  SettingRow RemoteValue(string chain,string title,Func<NetRules,string> text){return new SettingRow(title,()=>RemoteRule(chain,text));}
  SettingGroup[] RuleGroups(string chain){
   string name=NetScope.Title(chain);
   var entry=new SettingGroup("Entrada e custos · "+name,"Valores em uso somente nesta rede. Custos da rede são medidos, não copiados da BNB.",
    RemoteValue(chain,"Valor da entrada",r=>Fmt.Money(r.Entry)),RemoteValue(chain,"Capital de referência",r=>Fmt.Money(r.Start)),
    new SettingRow("Custo de ida e volta",()=>{var w=ActiveDesk(chain);return w==null?Fmt.None:Fmt.Money(w.Trader.View().CostUsd);}),
    RemoteValue(chain,"Desvio de preço",r=>Fmt.Pct(r.SlipPct)),new SettingRow("Editar regras desta rede","Mantém a carteira e inicia outra amostra se houver alteração.",B("Editar",()=>DeskEdit(ActiveDesk(chain)),Tone.Quiet,"sliders-horizontal")));
   var exits=new SettingGroup("Saídas · "+name,"As posições abertas conservam as regras da compra delas.",
    RemoteValue(chain,"Take profit",r=>Fmt.Pct(r.TakeProfit)),RemoteValue(chain,"Stop loss por posição",r=>Fmt.Pct(r.Stop)),
    RemoteValue(chain,"Distância do trailing",r=>Fmt.Pct(r.Trail)),RemoteValue(chain,"Prazo",r=>r.MaxMinutes+" min"),
    new SettingRow("Editar saídas","Alterações valem para as próximas compras simuladas.",B("Editar",()=>DeskEdit(ActiveDesk(chain)),Tone.Quiet,"sliders-horizontal")));
   var risk=new SettingGroup("Risco por carteira · "+name,"Os limites de risco impedem novas compras; as saídas continuam monitoradas. Não há desligamento automático.",
    RemoteValue(chain,"Posições máximas",r=>r.MaxPositions.ToString()),RemoteValue(chain,"Exposição máxima",r=>Fmt.Money(r.Exposure)),
    RemoteValue(chain,"Drawdown máximo",r=>Fmt.Pct(r.DrawdownPct)),RemoteValue(chain,"Perda diária máxima",r=>Fmt.Money(r.DayLoss)),
    RemoteValue(chain,"Perdas seguidas no dia",r=>r.LossRow.ToString()),new SettingRow("Editar limites de risco","O stop por posição permanece independente.",B("Editar",()=>DeskEdit(ActiveDesk(chain)),Tone.Quiet,"sliders-horizontal")));
   return new[]{entry,exits,risk};
  }
  SettingGroup ProfileGroup(string chain){
   var rows=new List<SettingRow>();
   foreach(var name in PaperProfile.All.Select(p=>p.Name)){
    string profile=name;
    rows.Add(RemoteValue(chain,profile,r=>{var p=r.Profiles.FirstOrDefault(x=>x.Name==profile);return p==null?Fmt.None:"Liq. "+Fmt.Usd(p.MinLiq)+" · Vol. "+Fmt.Usd(p.MinVol)+" · MC "+Fmt.Usd(p.MinCap)+" a "+Fmt.Usd(p.MaxCap)+" · Idade "+p.MinAge+" a "+p.MaxAge+" min";}));
   }
   rows.Add(new SettingRow("Limites por perfil","Ajustes pertencem apenas à "+NetScope.Title(chain)+". O perfil mais cuidadoso que aceitar o token é utilizado.",B("Editar perfis",()=>DeskLimits(ActiveDesk(chain)),Tone.Quiet,"filter")));
   return new SettingGroup("Perfis · "+NetScope.Title(chain),"Mesmos perfis de análise; limites próprios da rede. Contagens por perfil não estão disponíveis onde o motor não as registra.",rows.ToArray());
  }
  SettingGroup BnbRulesLink(bool profiles){return new SettingGroup("BNB Chain","A BNB usa o motor V7.4 e sua própria página de regras.",new SettingRow(profiles?"Limites por perfil":"Limites e custos","Abre a tela original da BNB, sem modificar os parâmetros.",B("Abrir BNB",()=>{ShowChain(Chains.Bsc);Go("Agente",profiles?3:2);},Tone.Quiet,"arrow-right")));}
  Control ScopedRules(bool profiles){
   if(NetScope.Shown==NetScope.Everything){
    var cols=new List<SettingGroup[]> {new[]{BnbRulesLink(profiles)}};
    foreach(var chain in StudiesP2.Networks)cols.Add(profiles?new[]{ProfileGroup(chain)}:RuleGroups(chain));
    return new SettingsPage(cols.ToArray());
   }
   string selected=NetScope.Shown;
   if(selected==Chains.Bsc)return new SettingsPage(new[]{BnbRulesLink(profiles)});
   if(profiles)return new SettingsPage(new[]{ProfileGroup(selected)});
   return new SettingsPage(RuleGroups(selected).Select(g=>new[]{g}).ToArray());
  }
  static void ReplaceRules(Panel holder,Control control){
   foreach(var previous in holder.Controls.Cast<Control>().ToArray())previous.Dispose();
   holder.Controls.Clear();control.Dock=DockStyle.Fill;holder.Controls.Add(control);
  }
  // The same visual primitives as the BNB central: state, four independent risk
  // gauges, a flow and decisions. No value is manufactured for a missing reading.
  void RefreshAgentVisual(NetSheet s,NetPurse[] balances){
   if(s.AgentState==null)return;
   var remote=desks.Where(w=>!w.Old&&NetScope.Has(w.Trader.Chain)).Select(w=>new{Work=w,View=w.Trader.View()}).ToArray();
   var blocks=remote.Where(x=>Studies.On(x.Work.Switch)&&!string.IsNullOrEmpty(x.View.Block)).Select(x=>NetScope.Title(x.View.Chain)+": "+x.View.Block).ToList();
   int blockedCount=blocks.Count;
   if(NetScope.Has(Chains.Bsc)&&autoPaper.Checked){blocks.AddRange(riskStops);blockedCount+=Math.Min(riskStops.Count,balances.Count(x=>x.Chain==Chains.Bsc&&x.Auto));}
   int activeCount=balances.Count(x=>x.Auto);
   bool trouble=balances.Any(x=>x.Trouble||x.Unread),allBlocked=activeCount>0&&blockedCount>=activeCount;
   string state=trouble?"Verificar":allBlocked?"Entradas bloqueadas":blocks.Count>0?"Parcial":balances.Any(x=>x.Auto)?"Auto Paper ativo":"Em espera";
   var tint=trouble||blocks.Count>0?Theme.Amber:balances.Any(x=>x.Auto)?Theme.Green:Theme.Text3;
   var agent=new AgentStatus{Label=state,Detail=string.Join(" · ",balances.Select(p=>p.Name+": "+p.State)),Tint=tint,Icon=trouble||blocks.Count>0?"triangle-alert":"activity",Working=balances.Any(x=>x.Working),CanPause=true};
   var sum=AgentTotal(balances);
   s.AgentState.Set(agent,blocks,new Figure("Auto Paper",balances.Count(p=>p.Auto)+" de "+balances.Length),new Figure("Posições",sum.Count(sum.Held)),new Figure("Realizado hoje",Fmt.Signed(sum.Today)));
   var gauges=new Gauge[4];string[] labels={"Exposição","Drawdown","Perda do dia","Perdas seguidas"};
   Action<int,string,double?,double,string,string> put=(i,network,value,limit,shown,target)=>{
    double? pct=value.HasValue&&limit>0?value/limit*100:null;
    if(gauges[i]!=null&&(!pct.HasValue||gauges[i].Percent.HasValue&&gauges[i].Percent>=pct))return;
    gauges[i]=new Gauge{Name=labels[i],Text=shown+" de "+target,Percent=pct,Tip=()=>new Tip(labels[i],"Limite individual; nenhuma soma entre redes.").Row("Rede",network).Row("Em uso",shown).Row("Limite",target)};
   };
   foreach(var x in remote){
    var v=x.View;var r=v.Rules;var p=balances.FirstOrDefault(z=>z.Key==x.Work.Trader.Book.Folder);if(p==null)continue;string n=NetScope.Title(v.Chain);
    var today=v.Sales.Where(t=>t.At.ToLocalTime().Date==DateTime.Now.Date).ToArray();
    double? lost=v.Equity.HasValue&&!v.Unread?(double?)Math.Max(0,-(today.Sum(t=>t.Pnl)+v.Held.Sum(h=>Math.Min(0,(h.Net??0)-h.Position.Cost)))):null;
    double? row=v.Unread?(double?)null:today.Reverse().Where(t=>t.Last).TakeWhile(t=>t.TotalPnl<0).Count();
    put(0,n,p.Exposure,r.Exposure,Fmt.Money(p.Exposure),Fmt.Money(r.Exposure));put(1,n,p.Draw,r.DrawdownPct,Fmt.Pct(p.Draw),Fmt.Pct(r.DrawdownPct));
    put(2,n,lost,r.DayLoss,Fmt.Money(lost),Fmt.Money(r.DayLoss));put(3,n,row,r.LossRow,row.HasValue?row.Value.ToString():Fmt.None,r.LossRow.ToString());
   }
   if(NetScope.Has(Chains.Bsc))foreach(var p in balances.Where(x=>x.Chain==Chains.Bsc)){
    string name=p.Key.Substring("bsc|".Length);if(!books.ContainsKey(name))continue;
    ViewBook(name,()=>{
     double? lost=p.Equity.HasValue?(double?)Math.Max(0,-(Today(book)+OpenLoss())):null;
     var today=book.History.Where(x=>x.Time.ToLocalTime().Date==DateTime.Now.Date).ToArray();double row=today.Reverse().Where(t=>t.OutcomePnl.HasValue).TakeWhile(t=>t.OutcomePnl.Value<0).Count();
     put(0,"BNB Chain",p.Exposure,(double)exposure.Value,Fmt.Money(p.Exposure),Fmt.Money((double)exposure.Value));put(1,"BNB Chain",p.Draw,(double)ddLimit.Value,Fmt.Pct(p.Draw),Fmt.Pct((double)ddLimit.Value));
     put(2,"BNB Chain",lost,(double)dailyLoss.Value,Fmt.Money(lost),Fmt.Money((double)dailyLoss.Value));put(3,"BNB Chain",row,(double)lossStreak.Value,row.ToString(),lossStreak.Value.ToString());
    });
   }
   for(int i=0;i<gauges.Length;i++)if(gauges[i]==null)gauges[i]=new Gauge{Name=labels[i],Text=Fmt.None};
   s.AgentRisk.Set(NetScope.Shown==NetScope.Everything?"Maior uso conhecido por limite":"Rede selecionada",gauges);
   var stages=new List<PipeStage>();
   if(NetScope.Shown==NetScope.Everything){
    if(NetScope.Has(Chains.Bsc))stages.Add(new PipeStage{Name="BNB Chain",Count=shownViews.Count,Waiting=true,Note="Radar"});
    foreach(var x in remote)stages.Add(new PipeStage{Name=NetScope.Title(x.View.Chain),Count=x.View.Known,Waiting=true,Note="Mercados conhecidos"});
    s.AgentFlow.Set("Mercados por rede","Etapas distintas · abra o funil para detalhes",stages);
   }else{
    foreach(var x in remote)foreach(var stage in x.View.Funnel)stages.Add(new PipeStage{Name=stage.Key,Count=stage.Value,Note="Última avaliação"});
    s.AgentFlow.Set("Fluxo de decisão deste ciclo",NetScope.Title(NetScope.Shown),stages);
   }
   s.AgentTimeline.Invalidate();
  }
  void RefreshRulePages(NetSheet s){
   if(s.RulePage==null)return;
   if(s.RuleScope!=NetScope.Shown){
    s.RuleScope=NetScope.Shown;ReplaceRules(s.RulePage,ScopedRules(false));ReplaceRules(s.ProfilePage,ScopedRules(true));
   }
   if(s.Tabs.Page==s.RulePage||s.Tabs.Page==s.ProfilePage)s.Tabs.Page.Refresh();
  }
 }
}
