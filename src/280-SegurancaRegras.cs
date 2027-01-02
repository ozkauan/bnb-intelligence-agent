using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // Round P2, front C. What a token of Solana or Ethereum must prove before a simulated purchase. BNB Chain keeps its own audit, and nothing here is read by it.
 // Three states and no score: one failure refuses, one doubt waits, and only everything proved approves. What was not read is a doubt, never a good sign.
 public static class SafetyRules {
  public const string Version="S2";
  // The same limits of the profiles of BNB Chain (PaperProfile.SecurityGate and EvidenceResearch.ChainGate).
  public const double MaxTaxPct=5,TrapTaxPct=50,MaxTopPct=45,MaxCreatorPct=10,MaxTopGap=5,MaxCreatorGap=2,OverlapPct=25,BlockSharePct=50,RepeatPct=50;
  public const int MinWallets=10,MinTransfers=5,MinRecipients=3,BlockWallets=8,MultiTx=3;
  // New here, and chosen before seeing any result of an operation: premises, not measures. LP that nobody can take back, and wallets that received the same amount.
  public const double MinLockedPct=95,MinSharePct=.1,TwinSpread=.02,TwinPct=10,SupplyGap=.001;public const int Twins=8,LockHours=24;
  // What changed since the first reading of the same token. SupplyGap also serves here.
  public const double TaxStep=1;
  public static string Of(string chain){
   var all=new object[]{Version,chain,MaxTaxPct,TrapTaxPct,MaxTopPct,MaxCreatorPct,MaxTopGap,MaxCreatorGap,OverlapPct,BlockSharePct,RepeatPct,MinWallets,MinTransfers,MinRecipients,BlockWallets,MultiTx,MinLockedPct,MinSharePct,TwinSpread,TwinPct,SupplyGap,Twins,LockHours,TaxStep,chain==Chains.Solana?SolanaSafety.Rules:EthereumSafety.Rules};
   return Version+"-"+History.Hash(string.Join("|",all.Select(x=>Convert.ToString(x,CultureInfo.InvariantCulture))),8);
  }
 }

 // The checks of one audit. Every network declares what it must check before beginning, so a check that nobody made stays unknown and stops the purchase.
 public sealed class SafetySheet {
  readonly List<SafetyCheck> rows;readonly AssetKey key;readonly string rules;public double? BuyTax,SellTax,Most;public string Creator;
  public SafetySheet(AssetKey key,string rules,params string[] plan){this.key=key;this.rules=rules;rows=plan.Select(p=>{int cut=p.IndexOf('=');return new SafetyCheck{Key=p.Substring(0,cut),Title=p.Substring(cut+1),Why="não consultado"};}).ToList();}
  SafetyCheck Row(string k){return rows.First(r=>r.Key==k);}
  public bool Known(string k){return Row(k).State!=SafetyMark.Unknown;}public bool Bad{get{return rows.Any(r=>r.State==SafetyMark.Failed);}}
  // A failure stays: a later source that says that all is well does not erase it.
  void Set(string k,SafetyMark m,string text,NetResult from,long block,double? value,bool critical,bool stops=false){var r=Row(k);if(r.State==SafetyMark.Failed)return;r.State=m;if(m==SafetyMark.Unknown){r.Why=text;r.Text=null;}else{r.Text=text;r.Why=null;}r.Value=value;r.Critical=critical;r.StopsSale=stops;if(from!=null){r.Source=from.Source;r.KnownAt=from.Received;}r.Block=block>0?(long?)block:null;}
  public void Pass(string k,string text,NetResult from,long block=0,double? value=null){Set(k,SafetyMark.Passed,text,from,block,value,false);}
  // critical = it also justifies leaving a position. Only for what was read. stops = nobody can sell now, and then the position is worth nothing.
  public void Fail(string k,string text,NetResult from,long block=0,double? value=null,bool critical=false,bool stops=false){Set(k,SafetyMark.Failed,text,from,block,value,critical||stops,stops);}
  public void Doubt(string k,string why,NetResult from=null,long block=0){Set(k,SafetyMark.Unknown,why,from,block,null,false);}
  // This row exists only when something changed: a token that was never seen before has nothing to compare, and that is not a proof of anything.
  public void Moved(string text,NetResult from,long block,bool critical){if(!rows.Any(r=>r.Key=="mudou"))rows.Add(new SafetyCheck{Key="mudou",Title="Mudança depois da primeira leitura"});Fail("mudou",text,from,block,null,critical);}
  public SafetyVerdict Close(){
   if(Bad)foreach(var r in rows.Where(r=>r.State==SafetyMark.Unknown&&r.KnownAt==DateTime.MinValue))r.Why="não consultado, porque outro motivo já recusa";var read=rows.Where(r=>r.KnownAt!=DateTime.MinValue).Select(r=>r.KnownAt).ToArray();
   var v=new SafetyVerdict{Asset=key,Rules=rules,Checks=rows.ToArray(),Creator=Creator,MostTokens=Most,BuyTaxPct=BuyTax,SellTaxPct=SellTax,KnownAt=read.Length==0?DateTime.UtcNow:read.Min()};v.ExpiresAt=v.KnownAt.AddMinutes(SafetyVerdict.Minutes);
   v.State=Bad?SafetyState.Refused:rows.Any(r=>r.State==SafetyMark.Unknown)||!BuyTax.HasValue||!SellTax.HasValue?SafetyState.Waiting:SafetyState.Approved;
   v.Reasons=rows.Where(r=>r.State==SafetyMark.Failed).Select(r=>r.Title+": "+r.Text).Concat(Bad?new string[0]:rows.Where(r=>r.State==SafetyMark.Unknown).Select(r=>r.Title+": "+r.Why)).ToArray();return v;
  }
 }

 // How each answer is known. What somebody says is never written as if the chain had been read, and an inference never as a fact.
 public static class SafetyNature {
  public const string Proven="comprovada",Declared="declarada",Inferred="inferida",Unknown="desconhecida",Experimental="experimental";
  static readonly string[] inferred={"iguais","blocos","transferencias"};
  public static string Of(SafetyCheck c){return c.State==SafetyMark.Unknown?Unknown:inferred.Contains(c.Key)?Inferred:c.Source==SafetySources.GoPlus||c.Source==SafetySources.Honeypot||!c.Block.HasValue?Declared:Proven;}
  public static string Tip(string n){switch(n){case Proven:return "Lido na cadeia, com o bloco da leitura.";case Declared:return "Dito por uma fonte de fora. Não foi refeito na cadeia.";case Inferred:return "Conclusão sobre fatos lidos na cadeia. Pode haver outra explicação.";case Experimental:return "Indicador em estudo. Não aprova nem recusa.";default:return "Não foi lido. Impede a compra.";}}
 }
 // The first facts of each token, to notice what changed after the market opened. Only in the memory: after a restart the comparison begins again.
 public sealed class SafetyPast {
  public const int Keep=2000;sealed class Row {public string Code;public bool NoOwner;public double Least;public double? Tax;public long Order;}
  readonly Dictionary<string,Row> rows=new Dictionary<string,Row>(StringComparer.Ordinal);readonly object gate=new object();long order;
  Row Of(AssetKey k){Row r;if(!rows.TryGetValue(k.AssetId,out r)){if(rows.Count>=Keep)foreach(var old in rows.OrderBy(x=>x.Value.Order).Take(Keep/4).Select(x=>x.Key).ToArray())rows.Remove(old);rows[k.AssetId]=r=new Row();}r.Order=++order;return r;}
  // Null = nothing worse than before. What was destroyed lowers the supply, and then the smallest one is the reference.
  public string Supply(AssetKey k,double now){lock(gate){var r=Of(k);if(!(now>0))return null;if(r.Least>0&&now>r.Least*(1+SafetyRules.SupplyGap))return "a oferta cresceu "+SafetyMath.Pct(100*(now/r.Least-1))+" desde a primeira leitura";if(!(r.Least>0)||now<r.Least)r.Least=now;return null;}}
  public string Code(AssetKey k,string code){lock(gate){var r=Of(k);string hash=History.Hash(code,16);if(r.Code==null)r.Code=hash;return r.Code==hash?null:"o código do contrato não é o da primeira leitura";}}
  public string Owner(AssetKey k,bool nobody){lock(gate){var r=Of(k);if(nobody)r.NoOwner=true;return !nobody&&r.NoOwner?"o contrato estava sem dono e voltou a ter um":null;}}
  public string Tax(AssetKey k,double most){lock(gate){var r=Of(k);if(!r.Tax.HasValue||most<r.Tax)r.Tax=most;return most-r.Tax.Value>=SafetyRules.TaxStep?"o imposto subiu de "+SafetyMath.Pct(r.Tax.Value)+" para "+SafetyMath.Pct(most):null;}}
 }
 // What one audit read and the experimental indicators may use without asking again. It never goes back to the decision.
 public sealed class SafetyLeft {
  public long Block;public string Creator,Market;public double? Supply;public EvmLedger Ledger; // Ethereum
  public string Mint,CoinCreator;public bool? Migrated;public string[] Largest=new string[0]; // Solana. Largest = the biggest wallets, without the pool and the destroyed
 }

 public static class SafetyMath {
  public static string Pct(double v){return v.ToString("0.##",CultureInfo.InvariantCulture)+"%";}
  // Wallets that hold almost the same amount: the footprint of one buyer in many wallets, or of a distribution. It looks at the biggest group within the spread.
  public static int TwinGroup(IEnumerable<double> shares,out double pct){
   var a=shares.Where(x=>x>=SafetyRules.MinSharePct).OrderByDescending(x=>x).ToArray();int best=0;pct=0;
   for(int i=0;i<a.Length;i++){int j=i;double sum=0;while(j<a.Length&&a[j]>=a[i]*(1-SafetyRules.TwinSpread))sum+=a[j++];if(j-i>=SafetyRules.Twins&&sum>pct){best=j-i;pct=sum;}}return best;
  }
  public static void TwinCheck(SafetySheet s,IEnumerable<double> shares,NetResult r,long block){
   double pct;int n=TwinGroup(shares,out pct);if(n>0&&pct>=SafetyRules.TwinPct)s.Fail("iguais",n+" carteiras com quase o mesmo saldo somam "+Pct(pct)+" da oferta",r,block,pct);else s.Pass("iguais",n==0?"nenhum grupo de "+SafetyRules.Twins+" carteiras com saldo igual":n+" carteiras com saldo parecido somam "+Pct(pct),r,block,pct);
  }
  // The tax that the simulation charges. One value for each side, and the biggest of the sources.
  public static void TaxCheck(SafetySheet s,double? buy,double? sell,NetResult r,long block=0){
   if(!(buy>=0&&buy<=100)||!(sell>=0&&sell<=100)){s.Doubt("imposto","a fonte não informou o imposto de compra e de venda",r,block);return;}
   s.BuyTax=buy;s.SellTax=sell;string text="compra "+Pct(buy.Value)+", venda "+Pct(sell.Value);double most=Math.Max(buy.Value,sell.Value);if(most>SafetyRules.MaxTaxPct)s.Fail("imposto",text,r,block,most,sell>=SafetyRules.TrapTaxPct);else s.Pass("imposto",text,r,block,most);
  }
 }

 // GoPlus, the same source that the audit of BNB Chain uses. Its free limit is 30 requests a minute for the whole computer (docs.gopluslabs.io, 12/2026), and the agent comes first.
 public static class SafetySources {
  public const string GoPlus="api.gopluslabs.io",Honeypot="api.honeypot.is";
  public static void Register(){
   SpareWeb.Register(new WebSource{Host=GoPlus,Name="Segurança 1",PerMinute=30,Reserve=18,Networks=StudiesP2.Networks});
   // Honeypot.is publishes no number for the use without a key. Ten a minute is a caution, and the agent keeps most of it.
   SpareWeb.Register(new WebSource{Host=Honeypot,Name="Segurança 2",PerMinute=10,Reserve=6,Networks=new[]{Chains.Ethereum}});
  }
  public static NetJson Ask(string study,string chain,string url,StudyPriority priority){
   var r=new NetJson{Source=new Uri(url).Host};WebAnswer a;try{a=SpareWeb.Now.Ask(new WebAsk{Study=study,Chain=chain,Url=url,Priority=priority});}catch(Exception e){var now=DateTime.UtcNow;a=new WebAnswer{Issue=AskIssue.Transient,Why="sem resposta: "+e.GetType().Name,AskedAt=now,ReceivedAt=now};}
   r.Asked=a.AskedAt;r.Received=a.ReceivedAt;r.Ms=a.LatencyMs;r.Why=a.Why;r.Sent=a.Ok||a.Status>0||a.Issue==AskIssue.Transient;r.Fault=a.Ok?NetFault.None:a.Issue==AskIssue.Off?NetFault.Off:a.Issue==AskIssue.Limited?NetFault.Limited:a.Issue==AskIssue.Busy?NetFault.Busy:a.Status>0?NetFault.Http:NetFault.Unreachable;
   if(r.Ok){r.Json=SpareWeb.Json(a.Text);if(r.Json==null){r.Fault=NetFault.Malformed;r.Why="a resposta não é JSON";}}return r;
  }
 }
 // The access that one audit uses. The switch of the study changes with the reason: looking for a purchase, or watching what is already bought.
 public sealed class SafetyAccess {
  public SafetyPast Past=new SafetyPast();public readonly SafetyLeft Left=new SafetyLeft();public NetAccess Net;public string Study;public StudyPriority Priority;public bool Holding{get{return Priority<=StudyPriority.Position;}}
  public NetJson Web(string url){if(Net.Stopped!=null){var now=DateTime.UtcNow;return new NetJson{Fault=NetFault.Off,Why=Net.Stopped,Sent=false,Source=new Uri(url).Host,Asked=now,Received=now};}return SafetySources.Ask(Study,Net.Chain.Id,url,Priority);}
  public static string Why(NetResult r){return r.Why??NetResult.Name(r.Fault);}
  public static string Why(NetValues r,int i){return !r.Ok?Why(r):r.Errors[i]!=null?RpcCauses.Name(r.Errors[i].Cause):"a fonte não informou";}
 }
}
