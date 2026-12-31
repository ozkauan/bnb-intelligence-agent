using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // The clock of the replay. View is what every tab, chart and text receives: with the future hidden it is another object, without what the program learned after Now.
 public sealed class CaseReplay {
  public readonly OperationCase Full;public DateTime Now;bool hide;OperationCase view;DateTime seen;public readonly DateTime Start;readonly DateTime[] stops;
  public CaseReplay(OperationCase c){
   Full=c;stops=c.Events.Select(e=>e.Known).Concat(c.Checks.Select(k=>k.Known)).Concat(c.Cash.Select(m=>m.At)).Concat(c.Readings.Where(r=>r.Why!=null).Select(r=>r.Known)).Distinct().OrderBy(t=>t).ToArray();
   Start=c.Opened;if(stops.Length>0&&stops[0]<Start)Start=stops[0];if(Start<c.From)Start=c.From;Now=c.Opened;
  }
  public bool Hide{get{return hide;}set{if(value==hide)return;hide=value;view=null;if(value)Now=Full.Opened;}}
  public OperationCase View{get{if(!hide)return Full;if(view==null||seen!=Now){view=Full.Upto(Now);seen=Now;}return view;}}
  // Where the bar ends. While the future is hidden it is the longest time that the rules allowed, which was known at the purchase. The real end never appears in it.
  public DateTime Limit{get{var plan=Full.Opened.AddMinutes(StudyRules.Duration(Full.MaxMinutes));if(!hide)return Full.Done?Full.Closed.AddMinutes(CaseReader.Tail):plan;if(View.Done)return View.Closed.AddMinutes(CaseReader.Tail);return Now>plan?Now:plan;}}
  public void To(DateTime t){var last=Full.Done&&Full.Closed<=t?Full.Closed.AddMinutes(CaseReader.Tail):DateTime.MaxValue;Now=t<Start?Start:t>last?last:t;}
  public void Move(double seconds){To(Now.AddSeconds(seconds));}
  // Without another event it walks one minute, so the button does not tell that nothing else will happen.
  public void Next(){foreach(var t in stops)if(t>Now){To(t);return;}Move(60);}
  public void Back(){for(int i=stops.Length-1;i>=0;i--)if(stops[i]<Now){To(stops[i]);return;}To(Start);}
  public string State(){
   var c=View;if(!hide)return Full.Done?"Tudo à mostra, inclusive o que veio depois da venda. Ligue \"Ocultar o futuro\" para percorrer a operação.":"Operação aberta. Mostra o que foi registrado até a abertura desta janela.";
   string s=CaseAnalysis.Hour(Now);if(c.Opened==DateTime.MinValue)s+=", antes da compra";else if(c.Done)s+=", encerrada";else s+=", posição aberta há "+CaseReader.Sec((Now-c.Opened).TotalSeconds);
   var q=c.Quotes.LastOrDefault(x=>x.Engine&&!x.Refused);if(q!=null)s+=". Última cotação há "+CaseReader.Sec((Now-q.Known).TotalSeconds);var r=c.Readings.LastOrDefault();if(r!=null&&r.Whole.HasValue&&!c.Done)s+=". Líquido "+Fmt.Change(r.Whole);return s+".";
  }
 }

 // The same content of the window, as text, table and data. It receives the view, so what is hidden on the screen is not in the file either.
 public static class CaseDocument {
  public static List<CaseLine> Summary(OperationCase c){
   var l=new List<CaseLine>();var book=CaseAnalysis.Reconcile(c);Action<string,string,Basis,string> add=(i,v,n,r)=>l.Add(new CaseLine{Item=i,Value=string.IsNullOrEmpty(v)?"indisponível":v,Nature=string.IsNullOrEmpty(v)?Basis.Missing:n,Ref=r});
   add("Resultado",book.Net.HasValue?Fmt.Signed(book.Net)+", "+Fmt.Change(book.Net/c.Amount*100)+" de "+Fmt.Money(c.Amount):c.Done?null:"a operação não terminou",book.Net.HasValue?Basis.Fact:Basis.Missing,null);add("PnL e caixa",book.Verdict+". "+book.Why,book.Nature,null);
   if(book.PriceEffect.HasValue)add("Preço e custos","preço "+Fmt.Signed(book.PriceEffect)+", custos "+Fmt.Signed(-book.Costs),Basis.Fact,null);
   Action<List<CaseLine>,string[]> take=(from,items)=>{foreach(var i in items){var x=from.FirstOrDefault(y=>y.Item==i);if(x!=null)l.Add(x);}};
   take(CaseAnalysis.Entry(c),new[]{"Compra","Motivo da aprovação","Estratégia e perfil","Preço de referência, na observação","Preço usado na simulação","Preço pago, com os custos"});take(CaseAnalysis.Position(c),new[]{"Maior lucro líquido observado","Maior perda líquida observada","Tempo sem preço válido","Maior tempo com o mesmo preço"});
   take(CaseAnalysis.Exit(c),new[]{"Saída","Motivo registrado","Regra e valor","Do conteúdo novo até a venda"});
   if(c.Simulated.Count>0)foreach(var x in c.Simulated)add("Simulador: "+x.Title,x.Text,x.Nature,x.Ref);
   add("Registros usados",c.Logs?c.Events.Count+" fatos, "+c.Readings.Count(r=>!r.Sparse)+" leituras da posição e "+c.Quotes.Count+" cotações":"só a carteira e a ficha: os registros detalhados não foram encontrados",c.Logs?Basis.Fact:Basis.Missing,null);
   if(c.Done)add("Indisponível",c.Missing.Count+" itens, listados em Causas",Basis.Missing,null);return l;
  }
  public static string Text(OperationCase c,bool others){
   var b=new StringBuilder();Action<string> head=t=>b.Append("\r\n").Append(t.ToUpperInvariant()).Append("\r\n");Action<IEnumerable<CaseLine>> lines=all=>{foreach(var x in all)b.Append("  ").Append(x.Item.Trim()).Append(": ").Append(x.Value).Append("  [").Append(Finding.Label(x.Nature)).Append(x.Ref==null?"":", "+x.Ref).Append("]\r\n");};
   b.Append("INVESTIGAÇÃO DA OPERAÇÃO ").Append(c.Symbol).Append(", ").Append(Names.Label(c.Wallet)).Append("\r\nOperação simulada (paper trading). Contrato ").Append(string.IsNullOrEmpty(c.Address)?"não registrado":c.Address).Append(", pool ").Append(string.IsNullOrEmpty(c.Pair)?"não registrado":c.Pair).Append("\r\nHoras no fuso deste computador. Versão da investigação ").Append(OperationCase.Version).Append("\r\n");
   if(c.Cut.HasValue)b.Append("FUTURO OCULTO: só o que o programa sabia até ").Append(CaseAnalysis.Hour(c.Cut.Value)).Append(".\r\n");
   head("Resumo");lines(Summary(c));head("Informações na entrada");lines(CaseAnalysis.Entry(c));if(c.Checks.Count>0){head("Regras avaliadas antes da compra");foreach(var k in c.Checks)b.Append("  ").Append(k.Rule).Append(": ").Append(k.Value).Append(k.Limit==""?"":" (regra: "+k.Limit+")").Append(", ").Append(k.State).Append("  [").Append(k.Ref).Append("]\r\n");}
   head("Evolução da posição");lines(CaseAnalysis.Position(c));head("Saída");lines(CaseAnalysis.Exit(c));head("Caixa");lines(CaseAnalysis.Reconcile(c).Lines);
   head("Causas");foreach(var g in CaseAnalysis.Causes(c).GroupBy(f=>CaseAnalysis.Rank(f.Nature)).OrderBy(g=>g.Key)){b.Append("  ").Append(CaseAnalysis.Group(g.First().Nature)).Append("\r\n");foreach(var f in g)b.Append("    ").Append(f.Name).Append(": ").Append(f.Text).Append("\r\n");}
   if(c.Missing.Count>0){head("O que não é possível saber");foreach(var m in c.Missing)b.Append("  ").Append(m.What).Append(": ").Append(m.Why).Append("\r\n");}
   if(others&&!c.Cut.HasValue){string proof;var all=CaseAnalysis.WhatIf(c,out proof);head("E se (só retrospectiva)");b.Append("  ").Append(CaseAnalysis.Warning).Append("\r\n  ").Append(proof).Append("\r\n");foreach(var w in all)b.Append("  ").Append(w.Name).Append(": ").Append(w.Usd.HasValue?Fmt.Signed(w.Usd)+", "+Fmt.Change(w.Percent)+", saída "+w.Exit+" em "+Fmt.Age(w.Minutes):"inconclusivo").Append(". ").Append(w.Note).Append("\r\n");}
   head("Linha do tempo");foreach(var e in c.Events)b.Append("  ").Append(CaseAnalysis.Hour(e.Known)).Append(e.Late>=1?" (aconteceu "+CaseReader.Sec(e.Late)+" antes)":"").Append("  ").Append(e.Title).Append(": ").Append(e.Text).Append(e.Ref==null?"":"  ["+e.Ref+"]").Append("\r\n");return b.ToString();
  }
  static string Table(string header,IEnumerable<object[]> rows){var b=new StringBuilder(header+"\r\n");foreach(var r in rows)b.Append(string.Join(",",r.Select(DiagnosticsLog.Cell))).Append("\r\n");return b.ToString();}
  // Name and content of each file of the individual diagnosis.
  public static Dictionary<string,string> Files(OperationCase c){
   var js=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue};string proof=null;var others=c.Cut.HasValue?new List<CaseWhatIf>():CaseAnalysis.WhatIf(c,out proof);
   return new Dictionary<string,string>{{"investigacao.txt",Text(c,true)},{"investigacao.json",js.Serialize(new{Versao=OperationCase.Version,FuturoOcultoAte=c.Cut,PaperTrading=true,Id=c.Id,Carteira=c.Wallet,Token=c.Symbol,Contrato=c.Address,Par=c.Pair,Dex=c.Dex,Motor=c.Engine,Estrategia=c.Strategy,Perfil=c.Profile,Configuracao=c.ConfigKey,Abertura=c.Opened==DateTime.MinValue?(DateTime?)null:c.Opened,Encerramento=c.Done?(DateTime?)c.Closed:null,Resumo=Summary(c),Entrada=CaseAnalysis.Entry(c),Regras=c.Checks,Posicao=CaseAnalysis.Position(c),Saida=CaseAnalysis.Exit(c),Caixa=CaseAnalysis.Reconcile(c),Causas=CaseAnalysis.Causes(c),Indisponivel=c.Missing,Simulador=c.Simulated,Retrospectiva=new{Aviso=CaseAnalysis.Warning,Conferencia=proof,Casos=others}})},
    {"linha_do_tempo.csv",Table("programa_soube_utc,aconteceu_utc,atraso_s,tipo,titulo,texto,natureza,registro",c.Events.Select(e=>new object[]{e.Known,e.At,e.Late,e.Kind,e.Title,e.Text,Finding.Label(e.Nature),e.Ref}))},
    {"leituras.csv",Table("conhecido_utc,preco,bruto_pct,liquido_restante_pct,liquido_total_pct,saida_estimada_usd,liquidez,volume_5m,motivo,resumida,registro",c.Readings.Select(r=>new object[]{r.Known,r.Price,r.Gross,r.Rest,r.Whole,r.Exit,r.Liquidity,r.Volume,r.Why,r.Sparse,r.Ref}))},
    {"cotacoes.csv",Table("recebida_utc,cotacao_utc,fluxo,alimenta_o_motor,fonte,preco,mc,liquidez,volume_5m,compras_5m,vendas_5m,variacao_5m,recusada,identidade_valida,registro",c.Quotes.Select(q=>new object[]{q.Known,q.Seen,q.Flow,q.Engine,q.Source,q.Price,q.MC,q.Liquidity,q.Volume,q.Buys,q.Sells,q.Change,q.Refused,q.Valid,q.Ref}))}};
  }
 }
}
