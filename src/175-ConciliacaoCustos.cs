using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // Round P1.1, front D. The account of each closed operation, done again from what the wallet wrote, by a path that does not call the calculation of the engine.
 // It only reads. A difference is shown and published, and never corrected here.
 public sealed class CostCheck {
  public string Wallet,Key,Position,Symbol,Strategy,Why;public DateTime Closed;public bool Known=true;public double Bought,Sold; // Why = what does not match, or, when it is not known, what is missing
  public bool Ok{get{return Known&&Why==null;}}
  // Null when the operation did not end.
  public static CostCheck Of(string wallet,LedgerPosition p){
   if(p==null||!p.Done)return null;var c=new CostCheck{Wallet=wallet,Key=wallet+"|"+p.Key,Position=p.Trades.Select(t=>t.PositionId).FirstOrDefault(x=>x!=null),Symbol=p.Symbol,Strategy=p.Strategy,Closed=p.Closed,Bought=p.Bought,Sold=p.Sold};
   if(p.NoEntry){c.Known=false;c.Why="a compra não está no histórico";return c;}if(p.Trades.Any(t=>t.Costs==null)){c.Known=false;c.Why="custos não registrados nesta operação";return c;}if(!p.Registered.HasValue){c.Known=false;c.Why="resultado não registrado";return c;}
   double room=1e-6*Math.Max(1,p.Bought),held=0;Func<double,double,bool> far=(a,b)=>!(Math.Abs(a-b)<=room);
   foreach(var t in p.Trades){
    var x=t.Costs;bool buy=t.Side==Ledger.Purchase,last=t.OutcomePnl.HasValue;string which=buy?"compra":last?"venda final":"venda parcial";
    if(new[]{x.Gross,x.Gas,x.Fee,x.Tax,x.Slip,x.Impact,x.Blocked,x.Net}.Any(v=>double.IsNaN(v)||double.IsInfinity(v)||v<0)){c.Why=which+" com custo inválido";return c;}
    if(far(x.Gross,x.Total()+x.Net)){c.Why="os custos da "+which+" não somam o valor bruto";return c;}
    if(far(t.Amount,buy?x.Gross:x.Net)){c.Why="o valor da "+which+" difere dos custos gravados";return c;}
    if(buy){if(!(t.FillPrice>0)){c.Known=false;c.Why="compra sem preço registrado";return c;}held+=x.Net/t.FillPrice.Value;continue;}
    // A sale of zero is a pool that ended empty: it has no quantity to compare, and takes everything that was left.
    if(!(x.Gross>0)){if(!last){c.Known=false;c.Why="parte vendida desconhecida";return c;}held=0;continue;}if(!(t.FillPrice>0)){c.Known=false;c.Why="venda sem preço registrado";return c;}
    double left=held-x.Gross/t.FillPrice.Value,off=Math.Abs(left)*t.FillPrice.Value,near=Math.Max(room,1e-6*x.Gross);if(last?off>near:left<0&&off>near){c.Why="a "+which+(left<0?" vendeu mais":" vendeu menos")+" tokens do que a posição tinha";return c;}held=last?0:Math.Max(0,left);
   }
   if(far(p.Sold-p.Bought,p.Registered.Value))c.Why="o resultado gravado difere das compras e vendas";return c;
  }
  public static List<CostCheck> All(IEnumerable<KeyValuePair<string,Book>> books){return books.SelectMany(b=>Ledger.Build(b.Value).Select(p=>Of(b.Key,p))).Where(c=>c!=null).ToList();}
 }

 public partial class MainForm {
  readonly HashSet<string> costTold=new HashSet<string>(StringComparer.Ordinal);readonly Dictionary<string,Trade> costLast=new Dictionary<string,Trade>(StringComparer.Ordinal);DateTime costSince;
  partial void CostStart(){costSince=DateTime.UtcNow;}
  // One fact for each operation that ended in this session. What ended before was already told, or belongs to a build that did not check it.
  partial void CostTick(DateTime now){
   if(costSince==DateTime.MinValue)return;foreach(var b in books){
    var end=b.Value.History.LastOrDefault();Trade seen;if(end==null||costLast.TryGetValue(b.Key,out seen)&&object.ReferenceEquals(seen,end))continue;costLast[b.Key]=end;if(end.Time.ToUniversalTime()<costSince)continue;
    foreach(var p in Ledger.Build(b.Value).Where(p=>p.Done&&p.Closed>=costSince)){var c=CostCheck.Of(b.Key,p);if(!costTold.Add(c.Key)||!c.Known)continue;ReadyFeed.Tell(ReadyFeed.CostMatch,c.Ok?1:0,1,c.Why,Chains.Bsc,string.IsNullOrEmpty(c.Strategy)?null:c.Strategy);}
   }
  }
  partial void CostClose(){CostTick(DateTime.UtcNow);costSince=DateTime.MinValue;}
  internal string CostText(){
   var all=CostCheck.All(books);var bad=all.Where(c=>c.Known&&!c.Ok).ToArray();var b=new StringBuilder("CONTA DAS OPERAÇÕES ENCERRADAS\nCada operação é refeita com os custos gravados: componentes, valores, quantidade de tokens e resultado.\n\n");
   b.Append("Encerradas: "+all.Count+". Conferem: "+all.Count(c=>c.Ok)+". Não conferem: "+bad.Length+". Sem dados para conferir: "+all.Count(c=>!c.Known)+".\n");
   foreach(var g in bad.GroupBy(c=>c.Why).OrderByDescending(g=>g.Count()))b.Append("Não confere: "+g.Count()+", "+g.Key+".\n");foreach(var g in all.Where(c=>!c.Known).GroupBy(c=>c.Why).OrderByDescending(g=>g.Count()))b.Append("Sem dados: "+g.Count()+", "+g.Key+".\n");
   return b.Append(all.Count==0?"\nAinda não há operação encerrada.\n":"").ToString();
  }
  // The page appears with the study of the execution, or by itself when an operation does not match.
  partial void CostReport(List<StudyReport> to){if(ExecOn||CostCheck.All(books).Any(c=>c.Known&&!c.Ok))to.Add(new StudyReport{Front="P1.1-D",Title="Conta das operações encerradas",Text=CostText()});}
  partial void CostExport(string stage){
   using(var w=new StreamWriter(Path.Combine(stage,"custos_conciliados.csv"),false,new UTF8Encoding(true))){w.WriteLine("id_posicao,carteira,estrategia,encerramento_utc,comprado_usd,vendido_usd,situacao,motivo");
    foreach(var c in CostCheck.All(books))w.WriteLine(string.Join(",",new object[]{c.Position,c.Wallet,c.Strategy,c.Closed,c.Bought,c.Sold,c.Ok?"confere":c.Known?"não confere":"sem dados",c.Why}.Select(DiagnosticsLog.Cell)));}
  }
 }
}
