using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // One snapshot per explicit request. Grouping is only descriptive, never an input to the trader.
  static string StudyBand(double? n,double a,double b){
   if(!n.HasValue||n<0||double.IsInfinity(n.Value)||double.IsNaN(n.Value))return Fmt.None;
   return n<a?"< "+a:n<b?a+" a < "+b:"≥ "+b;
  }
  static double? Recorded(TradeEntry e,string key){
   double? n;return e.Traits!=null&&e.Traits.TryGetValue(key,out n)?n:null;
  }
  static List<GridRow> StudyComparison(PostStore[] stores,DateTime from,DateTime to){
   var rows=new List<GridRow>();
   foreach(var store in stores){
    string title=NetScope.Title(store.Chain);
    Action<object[]> add=parts=>rows.Add(new GridRow(rows.Count.ToString(),new object[]{title}.Concat(parts).Concat(Enumerable.Repeat<object>("",10-parts.Length)).ToArray()).Tint(0,NetMarks.Tint(store.Chain)));
    if(!store.Loaded||!string.IsNullOrEmpty(store.Fault)){add(new object[]{"—","Cobertura",store.Loaded?"Falha de leitura":"Aguardando leitura"});continue;}
    var cases=store.Cases(x=>x.Entry.At>=from&&x.Entry.At<to&&x.Entry.Cohort!=PostBnb.Manual);
    var refused=store.Refusals(x=>x.First.At>=from&&x.First.At<to&&x.First.Cohort!=PostBnb.Manual);
    var valid=cases.Where(x=>x.Entry.Origin==null).GroupBy(x=>x.Id,StringComparer.Ordinal).Select(g=>g.First()).ToArray();
    add(new object[]{"—","Sem origem comparável","Fora dos grupos",cases.Count(x=>x.Entry.Origin!=null)});
    foreach(var cohort in valid.Select(x=>x.Entry.Cohort).Concat(refused.Select(x=>x.First.Cohort)).Distinct()){
     var own=valid.Where(x=>x.Entry.Cohort==cohort).ToArray();
     var closed=own.Where(x=>x.Closed.HasValue&&x.Closed<to&&x.Net.HasValue).ToArray();
     add(new object[]{cohort,"Em aberto ou sem resultado","Fora dos grupos",own.Length-closed.Length});
     Action<string,Func<PostCase,string>> group=(metric,key)=>{
      foreach(var g in closed.GroupBy(key).OrderByDescending(z=>z.Count())){
       var later=g.Where(x=>x.After!=null&&x.After.At(60)!=null&&x.After.At(60).At<to&&x.After.At(60).Change.HasValue).Select(x=>x.After.At(60).Change.Value).ToArray();
       add(new object[]{cohort,metric,g.Key??Fmt.None,g.Count(),g.Select(x=>x.Independent).Distinct().Count(),g.Select(x=>x.Entry.At.ToLocalTime().Date).Distinct().Count(),g.Count(x=>x.Net<0),
        Fmt.Signed(g.Sum(x=>x.Net.Value)),g.All(x=>x.Costs.HasValue)?Fmt.Money(g.Sum(x=>x.Costs.Value)):Fmt.None,
        later.Length==0?Fmt.None:Fmt.Change(PostPatterns.Median(later))+" · "+later.Length+"/"+g.Count()});
      }
     };
     group("Estratégia",x=>x.Entry.Strategy);
     group("Idade do pool · min",x=>StudyBand(Recorded(x.Entry,TradeTraits.Age),5,60));
     group("Liquidez · US$",x=>StudyBand(x.Entry.Liquidity,10000,50000));
     group("Volume 5 min · US$",x=>StudyBand(Recorded(x.Entry,TradeTraits.Volume),500,5000));
     group("Compras · %",x=>StudyBand(Recorded(x.Entry,TradeTraits.BuyShare),50,70));
     group("Descoberta · min",x=>StudyBand(x.Entry.DiscoveredAt<=x.Entry.At&&x.Entry.PairCreatedAt.HasValue?(double?)(x.Entry.DiscoveredAt.Value-x.Entry.PairCreatedAt.Value).TotalMinutes:null,1,5));
     foreach(var g in refused.Where(r=>r.First.Cohort==cohort).SelectMany(r=>r.First.Reasons.Select(reason=>new{Code=reason.Code??reason.Text,r.Address})).GroupBy(x=>x.Code).OrderByDescending(x=>x.Count()).Take(10))
      add(new object[]{cohort,"Recusas · top 10",Names.Human(g.Key),g.Select(x=>x.Address).Distinct().Count()});
    }
   }
   return rows;
  }
  void CompareStudies(){
   var k=post;
   if(k==null){Say("Sem leitura disponível. Confira Análise pós-operação em Geral.","Comparar estudos");return;}
   var grid=G("Rede","Coorte","Medida","Grupo","Casos","Independentes","Dias","Perdas","Líquido US$","Custos US$","Preço +1 h").Widths(95,155,160,155,65,100,45,55,90,85,130);
   var periods=Choice("24 horas","7 dias","30 dias","Todo o histórico");periods.SelectedIndex=1;
   var note=Note("");int serial=0;
   using(var f=new Form{Text="Laboratório · comparar as três redes",BackColor=Theme.Bg,Width=Theme.S(1280),Height=Theme.S(660),StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false}){
    Action load=async ()=>{
     int request=++serial;var to=DateTime.UtcNow;int i=periods.SelectedIndex;
     var start=i==3?DateTime.MinValue:to.AddDays(i==0?-1:i==1?-7:-30);
     note.Text="Lendo registros locais…";grid.Sync(new List<GridRow>());
     try{
      var rows=await Task.Run(()=>StudyComparison(k.Stores.ToArray(),start,to));
      if(f.IsDisposed||request!=serial||post!=k)return;
      grid.Sync(rows);note.Text="Por entrada até "+to.ToLocalTime().ToString("dd/MM HH:mm")+" · mesmas operações em vários grupos. Não some as linhas.";
     }catch(Exception){if(!f.IsDisposed&&request==serial)note.Text="Não foi possível ler a amostra.";}
    };
    f.Controls.Add(Stack(Frame(grid),Strip(new Picker(periods,170,"Período"),note),Strip(Note("Exploratório · sem validação cruzada. Recusas contam endereços por motivo. Preço +1 h mostra a mediana e a cobertura."))));
    f.Shown+=delegate{load();};periods.SelectedIndexChanged+=delegate{load();};f.ShowDialog(this);serial++;
   }
  }
 }
}
