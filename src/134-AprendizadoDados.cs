using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // One sample, with only what the checks, the division and the report need. The whole record stays on the disk.
 public sealed class LearnRow {
  public string Id,Kind,Opportunity,CA,Pool,Creator,Funder,Dex,Cohort,Build,Reason,Flaw,Part,PartWhy;public long Seq;public DateTime At;public bool First;public double? Liquidity;public int Group;public double Weight;
  public LearnOutcome[] Outcomes; // null = there is no result yet
 }
 public struct LearnOutcome {public char State;public bool Collapse,Doubt,Suspect,Lost;public float? Gross,Net,Max,Min;}

 // The stored records as a dataset: checks, chronological division and files for a program outside. It reads the disk and changes nothing in it.
 public sealed class LearnSet {
  public const string Division="D2",ExportVersion="E2",Train="treino",Validation="validacao",Test="teste",Out="fora";public const int CommonTokens=20;public const double CommonShare=.05;
  public readonly List<LearnRow> Rows=new List<LearnRow>();public readonly Dictionary<string,int> Flaws=new Dictionary<string,int>(StringComparer.Ordinal);public readonly Dictionary<string,Dictionary<string,int>> Absent=new Dictionary<string,Dictionary<string,int>>(StringComparer.Ordinal),Studies=new Dictionary<string,Dictionary<string,int>>(StringComparer.Ordinal);
  public readonly Dictionary<string,int> Coverage=new Dictionary<string,int>(StringComparer.Ordinal);public int Groups,CommonCreators,Orphans;public DateTime? Cut1,Cut2;public bool CutsFrozen;public string NoDivision;public long Seq;public bool Gap;long frozenSeq;public DateTime Made=DateTime.UtcNow;public string[] Problems=new string[0];
  internal static readonly string[] Horizons=ShadowStudy.Horizons.Select(h=>h.ToString(CultureInfo.InvariantCulture)).ToArray();
  internal static void Add(Dictionary<string,int> d,string k,int n=1){int v;d.TryGetValue(k,out v);d[k]=v+n;}
  static IEnumerable<Dictionary<string,object>> List(object o){var a=o as System.Collections.IEnumerable;return a==null||o is string?new Dictionary<string,object>[0]:a.OfType<Dictionary<string,object>>();}
  static object Of(Dictionary<string,object> d,string k){object v;return d!=null&&d.TryGetValue(k,out v)?v:null;}
  static double? N(Dictionary<string,object> d,string k){var v=Of(d,k);return v==null||v is string||v is bool?(double?)null:Convert.ToDouble(v,CultureInfo.InvariantCulture);}
  static string T(Dictionary<string,object> d,string k){return Convert.ToString(Of(d,k),CultureInfo.InvariantCulture);}

  // ---- Reading and checking
  // Why a sample cannot be used, or null. The collector already refuses what these rules look for: they exist to find a defect of it, or a file that was changed.
  public static string Flaw(HistoryEvent e){
   DateTime at;if(e.Text("esquema")!=LearnSchema.Version)return "escrita em outro esquema";if(!DateTime.TryParse(e.At,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out at))return "hora ilegível";
   if(e.Text("rede")!=LearnSchema.Chain)return "outra rede";if(string.CompareOrdinal(e.Text("cotacao_utc"),e.At)>0)return "informação do futuro: cotação";
   var g=e["grupos"] as Dictionary<string,object>;if(g!=null)foreach(var x in g){var two=x.Value as System.Collections.IEnumerable;var seen=two==null?null:two.Cast<object>().ElementAtOrDefault(1) as string;if(seen==null)return "grupo sem horário";if(string.CompareOrdinal(seen,e.At)>0)return "informação do futuro: "+x.Key;}
   foreach(var r in List(e["estudos"]))if(string.CompareOrdinal(T(r,"conhecido"),e.At)>0)return "informação do futuro: "+T(r,"nome");return N(e["valores"] as Dictionary<string,object>,"preco")>0?null:"sem preço";
  }
  static string FlawOf(HistoryEvent e,DateTime sample){
   if(e.When<sample)return "resultado anterior à amostra";var all=e["horizontes"] as Dictionary<string,object>;if(all==null)return "resultado ilegível";const string late="resultado com informação de depois do limite";
   foreach(var x in all){int h;var d=x.Value as Dictionary<string,object>;if(d==null||!int.TryParse(x.Key,NumberStyles.Integer,CultureInfo.InvariantCulture,out h))return "resultado ilegível";var read=N(d,"lido_min");if(read.HasValue&&read+.01<h)return "resultado lido antes do horizonte";if(read>h+LearnTrack.Window(h)||new[]{"max_min","min_min","colapso_min"}.Any(k=>N(d,k)>h+LearnTrack.Window(h))||new[]{"suspeita_min","confirmado_min","colapso_confirmado_min"}.Any(k=>N(d,k)>LearnTrack.EndMinutes))return late;}
   return new[]{"alerta_min","colapso_cadeia_min"}.Any(k=>N(e.Data,k)>LearnTrack.EndMinutes)?late:null;
  }
  static LearnOutcome[] Outcomes(HistoryEvent e){
   var all=e["horizontes"] as Dictionary<string,object>;Func<Dictionary<string,object>,string,float?> f=(d,k)=>{var v=N(d,k);return v.HasValue?(float?)v.Value:null;};
   return Horizons.Select(h=>{var d=Of(all,h) as Dictionary<string,object>;var s=T(d,"estado");return new LearnOutcome{State=s==LearnHorizon.Observed?'o':s==LearnHorizon.Partial?'p':'d',Collapse=T(d,"colapso")==LearnTrack.Inferred,Lost=T(d,"saida")==LearnTrack.NoPool,Suspect=N(d,"suspeita_bruto").HasValue&&!N(d,"confirmado_min").HasValue,Doubt=T(d,"colapso")=="desconhecido"||T(d,"colapso")=="suspeita",Gross=f(d,"bruto"),Net=f(d,"liquido"),Max=f(d,"max"),Min=f(d,"min")};}).ToArray();
  }
  static string Same(string s){return string.IsNullOrEmpty(s)?null:string.Intern(s);}
  public static LearnSet Read(HistoryStore store,HistoryStore.Cut cut=null,DateTime? c1=null,DateTime? c2=null,long upTo=0,Action<HistoryEvent> also=null,long until=0){
   var d=new LearnSet{frozenSeq=upTo};var byId=new Dictionary<string,LearnRow>(StringComparer.Ordinal);cut=cut??store.Mark();
   // The numbers of the records follow one another from 1, also after a fall: a jump is a day or a line that was lost.
   foreach(var e in store.Read(null,cut)){if(until>0&&e.Seq>until)break;if(also!=null)also(e);d.Take(e,byId);d.Gap|=e.Seq!=d.Seq+1;d.Seq=e.Seq;}d.Gap|=cut.Seq!=d.Seq;
   d.Finish(store.LastSeq>=0?store.Problems:null,c1,c2);return d;
  }
  // Records already in memory, for the tests.
  internal static LearnSet Of(IEnumerable<HistoryEvent> all,DateTime? c1=null,DateTime? c2=null,long upTo=0){var d=new LearnSet{frozenSeq=upTo};var byId=new Dictionary<string,LearnRow>(StringComparer.Ordinal);foreach(var e in all)d.Take(e,byId);d.Finish(null,c1,c2);return d;}
  void Take(HistoryEvent e,Dictionary<string,LearnRow> byId){
   if(e.Type==LearnSchema.Coverage){foreach(var x in e["contagem"] as Dictionary<string,object>??new Dictionary<string,object>())Add(Coverage,x.Key,Convert.ToInt32(x.Value,CultureInfo.InvariantCulture));Add(Coverage,"horas registradas");return;}
   if(e.Type==LearnSchema.Outcome){LearnRow owner;if(!byId.TryGetValue(e.Text("amostra"),out owner)){Orphans++;return;}string bad=FlawOf(e,owner.At);if(bad!=null){owner.Flaw=owner.Flaw??bad;return;}if(owner.Outcomes==null)owner.Outcomes=Outcomes(e);return;}
   if(e.Type!=LearnSchema.Sample)return;if(byId.ContainsKey(e.Id)){Add(Flaws,"repetida");return;}
   var first=List(e["carteiras"]).FirstOrDefault(c=>T(c,"decisao")!="aprovada");var r=new LearnRow{Id=e.Id,Seq=e.Seq,Kind=Same(e.Text("momento")),Opportunity=e.Text("oportunidade"),CA=Same(e.Text("ca")),Creator=Same(e.Text("criador")),Dex=Same(e.Text("dex")),Cohort=Same(e.Run.Cohort),Build=Same(e.Run.Build),Reason=Same(T(first,"filtro")),First=Equals(e["primeira"],true),Flaw=Flaw(e)};
   r.Pool=Same(ObservationResearch.Key(e.Text("ca"),e.Text("par"),e.Text("dex")));if(r.Flaw!="hora ilegível")r.At=e.When;byId[e.Id]=r;Rows.Add(r);var v=e["valores"] as Dictionary<string,object>;r.Liquidity=N(v,"liquidez");
   if(r.Flaw!=null)return;foreach(var x in e["faltam"] as Dictionary<string,object>??new Dictionary<string,object>())foreach(var name in ((System.Collections.IEnumerable)x.Value).OfType<string>()){Dictionary<string,int> w;if(!Absent.TryGetValue(name,out w))Absent[name]=w=new Dictionary<string,int>();Add(w,x.Key);}
   foreach(var s in List(e["estudos"])){Dictionary<string,int> w;string name=T(s,"nome");if(!Studies.TryGetValue(name,out w))Studies[name]=w=new Dictionary<string,int>();Add(w,T(s,"estado"));if(name=="financiador"&&PublicApi.IsAddress(T(s,"texto")))r.Funder=Same(T(s,"texto").ToLowerInvariant());}
  }
  void Finish(string[] problems,DateTime? c1,DateTime? c2){
   // After the cuts were frozen, a clock that went back cannot put a new sample among the old ones.
   if(frozenSeq>0&&c2.HasValue)foreach(var r in Rows)if(r.Flaw==null&&r.Seq>frozenSeq&&r.At<c2)r.Flaw="registrada depois do congelamento, com hora anterior ao corte";
   Problems=problems??Problems;Rows.Sort((a,b)=>a.At!=b.At?a.At.CompareTo(b.At):a.Seq.CompareTo(b.Seq));
   // Two opportunities of a pool that share time share the result. It can only happen after a change of the clock.
   var last=new Dictionary<string,LearnRow>(StringComparer.Ordinal);foreach(var r in Rows.Where(r=>r.Flaw==null)){LearnRow p;if(r.First){if(last.TryGetValue(r.Pool,out p)&&p.Opportunity!=r.Opportunity&&r.At-p.At<TimeSpan.FromMinutes(LearnKeeper.EpisodeMinutes)){r.Flaw="sobreposta a outra oportunidade do mesmo pool";continue;}last[r.Pool]=r;}else if(!last.TryGetValue(r.Pool,out p)||p.Opportunity!=r.Opportunity)r.Flaw="sem o começo da oportunidade";}
   foreach(var r in Rows.Where(r=>r.Flaw!=null))Add(Flaws,r.Flaw);Split(c1,c2);
  }

  // ---- Division D2: by time, never by draw. 60% of the samples for training, 20% for validation and the last 20% for the test, by the time of the sample.
  // Contracts with the same creator or the same funder form one group, and a group lives in one part only: the one where it began. What it did after the end of the part is left out.
  // A sample whose result ends after the end of its part is left out too, because its answer belongs to the time of the next one.
  // The three periods are read in order, and each one only knows itself and what came before. A link found later never joins, moves or weighs again a sample of an earlier
  // period: it only leaves the later sample out. So, with the same cuts, new data change nothing in the training and nothing in the validation.
  // An address behind many contracts is a platform and not a person: it joins nobody, or the whole market would be one group. That is decided once, in the first period where the
  // address appears, with the data of that period and of the earlier ones, and it holds for the later ones.
  // Weight = 1 / samples of the group that are in the same part. What is left out weighs zero.
  public void Split(DateTime? c1=null,DateTime? c2=null){
   var good=Rows.Where(r=>r.Flaw==null).ToArray();foreach(var r in Rows){r.Part=Out;r.PartWhy=r.Flaw;r.Group=0;r.Weight=0;}Cut1=c1;Cut2=c2;NoDivision=null;
   if(!c1.HasValue||!c2.HasValue){
    Join(good,new DateTime[0]);NoDivision=Groups<3||good.Length<5?"menos de três grupos independentes":Choose(good);
    if(NoDivision!=null){Cut1=Cut2=null;foreach(var r in good)r.PartWhy="sem divisão: "+NoDivision;return;}
   }
   Join(good,new[]{Cut1.Value,Cut2.Value});var reach=TimeSpan.FromMinutes(LearnTrack.EndMinutes);
   foreach(var r in good.Where(r=>r.PartWhy==null)){string part=r.At<Cut1?Train:r.At<Cut2?Validation:Test;var end=part==Train?Cut1.Value:Cut2.Value;if(part!=Test&&r.At+reach>=end)r.PartWhy="o resultado atravessa o corte";else r.Part=part;}
   foreach(var g in good.Where(r=>r.Part!=Out).GroupBy(r=>r.Group))foreach(var r in g)r.Weight=1.0/g.Count();
  }
  // A cut is the time of a sample, so samples of the same instant are never divided. The samples at 60% and 80% give the cuts when each part begins more than 125 minutes after the
  // one before it: otherwise they could be the same instant, or no result would fit in the part. When they do not serve, the cuts are the pair of times that leaves the most
  // samples in the smallest part, with the training counted three to one.
  string Choose(LearnRow[] good){
   int n=good.Length,later=0,t=0;double best=0;var gap=TimeSpan.FromMinutes(LearnTrack.EndMinutes);Cut1=good[n*6/10].At;Cut2=good[n*8/10].At;if(good[0].At+gap<Cut1&&Cut1+gap<Cut2)return null;
   // times = the first sample of each instant; done = how many samples have the whole result before it.
   var times=Enumerable.Range(0,n).Where(i=>i==0||good[i].At!=good[i-1].At).ToArray();var done=new int[times.Length];for(int k=0,r=0;k<times.Length;k++){while(good[r].At+gap<good[times[k]].At)r++;done[k]=r;}
   for(int k=0;k<times.Length;k++){
    if(done[k]==0)continue;int i=times[k];while(later<times.Length&&done[later]<=i)later++;if(later==times.Length)break;
    t=Math.Max(t,later);while(t<times.Length-1&&done[t]-i<n-times[t])t++;
    for(int j=Math.Max(later,t-1);j<=t;j++){double least=Math.Min(done[k]/3.0,Math.Min(done[j]-i,n-times[j]));if(least>best){best=least;Cut1=good[i].At;Cut2=good[times[j]].At;}}
   }
   return best>0?null:"faltam horários diferentes: treino, validação e teste precisam começar com mais de "+LearnTrack.EndMinutes+" minutos entre um e outro";
  }
  // Why this division cannot be kept for a study, or null.
  string Unfit(){
   if(NoDivision!=null)return NoDivision;var empty=new[]{Train,Validation,Test}.Where(p=>!Rows.Any(r=>r.Part==p)).Select(p=>p.Replace("validacao","validação")).ToArray();
   return empty.Length==0?null:"ficaria sem amostras a parte de "+string.Join(" e de ",empty)+", porque as que há repetem grupos de uma parte anterior";
  }
  void Join(LearnRow[] good,DateTime[] cuts){
   var parent=new Dictionary<string,string>(StringComparer.Ordinal);Func<string,string> root=k=>{string p;if(!parent.TryGetValue(k,out p)){parent[k]=k;return k;}while(p!=k){string up=parent[p];parent[k]=up;k=p;p=parent[k];}return k;};
   var common=new Dictionary<string,bool>(StringComparer.Ordinal);var owner=new Dictionary<string,int>(StringComparer.Ordinal);var began=new List<int>();var known=new HashSet<string>(StringComparer.Ordinal);var links=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);int from=0;
   foreach(var r in good){r.PartWhy=null;r.Group=0;}
   for(int period=0;period<=cuts.Length;period++){
    int to=from;while(to<good.Length&&(period==cuts.Length||good[to].At<cuts[period]))to++;var mine=good.Skip(from).Take(to-from).ToArray();from=to;var touched=new HashSet<string>(StringComparer.Ordinal);
    foreach(var r in mine){known.Add(r.CA);foreach(var link in new[]{r.Creator==null?null:"c:"+r.Creator,r.Funder==null?null:"f:"+r.Funder}){if(link==null)continue;HashSet<string> all;if(!links.TryGetValue(link,out all))links[link]=all=new HashSet<string>(StringComparer.Ordinal);all.Add(r.CA);touched.Add(link);}}
    foreach(var link in touched){bool many;int n=links[link].Count;if(!common.TryGetValue(link,out many))common[link]=many=n>CommonTokens||known.Count>=100&&n>known.Count*CommonShare;if(many)continue;
     string first=links[link].First();foreach(var ca in links[link]){string a=root(ca),b=root(first);if(a==b)continue;int x,y;bool hasA=owner.TryGetValue(a,out x),hasB=owner.TryGetValue(b,out y);parent[a]=b;if(hasA&&(!hasB||x<y))owner[b]=x;}}
    foreach(var r in mine){string k=root(r.CA);int g;if(!owner.TryGetValue(k,out g)){began.Add(period);owner[k]=g=began.Count;}r.Group=g;if(began[g-1]<period)r.PartWhy="o grupo já pertence a uma parte anterior";}
   }
   Groups=began.Count;CommonCreators=common.Values.Count(x=>x);
  }

  // ---- Files for a program outside. Samples and results stay in different files, joined only by the id, so nobody takes a result for a feature by accident.
  sealed class Manifest {public string Exportacao,Esquema,Primeiro,Ultimo,RegraAmostra,RegraDivisao,Corte1,Corte2,GeradoUtc,Aviso,Tabelas;public bool CortesCongelados;public long Seq;public Dictionary<string,long> Arquivos=new Dictionary<string,long>();public string[] Problemas;public Dictionary<string,int> Defeitos;}
  static readonly string[] Common={"seq","amostra","momento_utc","momento","oportunidade","primeira","rede","ca","par","dex","token","criador","cotacao_utc","relogio_atraso_s","build","motor","sessao","configuracao","coorte","esquema"};
  static readonly string[] Way={"estado","motivo","bruto","liquido","liquido_teto","max","max_min","min","min_min","liquidez","liquidez_pct","liquidez_min_pct","saida","colapso","colapso_min","colapso_confirmado_min","suspeita_bruto","suspeita_min","confirmado_min","lido_min","leituras","maior_intervalo_s","extremo","sem_negocios"},Reading={"nome","estado","valor","texto","fonte","conhecido","bloco","bloco_utc","cobertura","confianca","limite","motivo","regras"};
  static readonly Dictionary<string,string> Heads=new Dictionary<string,string>{{"amostras.csv",string.Join(",",Common.Concat(LearnSchema.Fields.Select(f=>f.Name)).Concat(new[]{"faltam_json","grupos_json","carteiras_json","custos_json"}))},{"resultados.csv","amostra,horizonte_min,alerta_min,colapso_cadeia,colapso_cadeia_min,cotacoes_recusadas,respostas_sem_o_par,"+string.Join(",",Way)},{"indicadores.csv","amostra,"+string.Join(",",Reading)},{"cobertura.csv","hora_utc,ate_utc,build,coorte,pools_avaliados,em_acompanhamento,contagem_json"}};
  // The answers whose names say less than they should.
  static readonly string[] About={"bruto|resultado|medido|%|Variação do preço. Vazio quando o preço extremo não foi confirmado","liquido|resultado|calculado|%|Com os custos configurados. É estimado, não é prova de venda","colapso|resultado|inferido|texto|Queda da liquidez informada pela fonte de cotações, em duas leituras. Não prova quem retirou","colapso_confirmado_min|resultado|medido|min|Minuto da segunda leitura",
   "colapso_cadeia|resultado|comprovado|texto|Só existe quando dois operadores da rede concordam. Vazio não quer dizer que não houve","colapso_cadeia_min|resultado|comprovado|min|Minuto em que os dois concordaram","suspeita_bruto|resultado|medido|%|Preço extremo visto na hora do horizonte. Sozinho não é resultado","suspeita_min|resultado|medido|min|Minuto da primeira leitura extrema","confirmado_min|resultado|medido|min|Minuto da leitura que confirmou o preço extremo. Vazio: não confirmado"};
  static string Line(IEnumerable<object> cells){return string.Join(",",cells.Select(c=>c is bool?((bool)c?"1":"0"):DiagnosticsLog.Cell(c)));}
  // The cuts of a study. The file is written once and never again: with it, every later export to the folder divides at the same two moments.
  // Selo is a hash of the other fields. It finds a file that was changed by mistake or by hand, not somebody who also makes the seal again; for that there are the manifest and the samples.
  public sealed class Frozen {public string Primeiro,Ultimo,RegraDivisao,Corte1,Corte2,CongeladoUtc,Selo;public long Seq;public string Seal(){return History.Hash(string.Join("|","cortes",Primeiro,Ultimo,RegraDivisao,Corte1,Corte2,CongeladoUtc,Seq.ToString(CultureInfo.InvariantCulture)));}}
  // Only the exact text that the export writes is a date here: anything else was changed.
  static DateTime? Exact(string s){var t=History.Time(s);return t!=DateTime.MinValue&&History.Text(t)==s?(DateTime?)t:null;}
  static IOException Broken(string why){return new IOException("Os cortes congelados desta pasta não conferem: "+why+". Nada foi escrito, e os arquivos continuam como estavam. Recoloque o "+FrozenFile+" original ou escolha outra pasta.");}
  public const string FrozenFile="cortes.json",Book="manifesto.json",Ready="prontidao.txt",Division1="divisao.csv",Words="dicionario.csv";
  // JSON as the export writes it, whatever the spaces, the lines and the order. A name twice, a value of another kind of text or anything left over is an error, where the
  // reader of .NET would keep the last one and say nothing.
  static readonly Regex Piece=new Regex("\"(?:[^\"\\\\]|\\\\.)*\"|[{}\\[\\],:]|[^\\s{}\\[\\],:\"]+|\""),Bare=new Regex("^(-?\\d+(\\.\\d+)?([eE][+-]?\\d+)?|true|false|null)$");
  static Dictionary<string,object> Strict(string text,JavaScriptSerializer js){
   var open=new Stack<HashSet<string>>();var all=Piece.Matches(text).Cast<Match>().Select(m=>m.Value).ToArray();
   for(int i=0;i<all.Length;i++){string x=all[i];if(x=="{")open.Push(new HashSet<string>(StringComparer.OrdinalIgnoreCase));else if(x=="[")open.Push(null);else if(x=="}"||x=="]"){if(open.Count==0)throw new FormatException("texto que sobra");open.Pop();}
    else if(x[0]=='"'){if(x.Length==1)throw new FormatException("texto incompleto");if(i+1<all.Length&&all[i+1]==":"){string name;try{name=js.Deserialize<string>(x);}catch(Exception){throw new FormatException("nome inválido");}if(open.Count==0||open.Peek()==null||!open.Peek().Add(name))throw new FormatException("campo repetido, "+name);}}else if(x!=","&&x!=":"&&!Bare.IsMatch(x))throw new FormatException("texto inválido");}
   Dictionary<string,object> d=null;try{d=js.DeserializeObject(text) as Dictionary<string,object>;}catch(Exception){}if(d==null||open.Count>0)throw new FormatException("texto incompleto");return d;
  }
  static string S(Dictionary<string,object> d,string k){var v=Of(d,k) as string;if(v==null)throw new FormatException("falta o campo "+k+", ou o tipo dele está errado");return v;}
  static long Whole(Dictionary<string,object> d,string k){var v=Of(d,k);if(!(v is int||v is long)||Convert.ToInt64(v)<0)throw new FormatException("falta o campo "+k+", ou o tipo dele está errado");return Convert.ToInt64(v);}
  static string Maybe(Dictionary<string,object> d,string k){if(d.ContainsKey(k)&&d[k]==null)return null;var v=S(d,k);if(!Exact(v).HasValue)throw new FormatException("data inválida em "+k);return v;}
  // Every field that decides something must be there, and they must agree with one another.
  static Manifest Manifesto(string text,JavaScriptSerializer js){
   var d=Strict(text,js);var m=new Manifest{Exportacao=S(d,"Exportacao"),Esquema=S(d,"Esquema"),Primeiro=S(d,"Primeiro"),Ultimo=S(d,"Ultimo"),RegraDivisao=S(d,"RegraDivisao"),Tabelas=Of(d,"Tabelas") as string,Corte1=Maybe(d,"Corte1"),Corte2=Maybe(d,"Corte2"),Seq=Whole(d,"Seq")};
   if(!(Of(d,"CortesCongelados") is bool))throw new FormatException("falta o campo CortesCongelados, ou o tipo dele está errado");m.CortesCongelados=(bool)d["CortesCongelados"];
   var files=Of(d,"Arquivos") as Dictionary<string,object>;if(files==null)throw new FormatException("falta o campo Arquivos, ou o tipo dele está errado");foreach(var f in files.Keys)m.Arquivos[f]=Whole(files,f);
   if((m.Corte1==null)!=(m.Corte2==null)||m.CortesCongelados&&(m.Corte1==null||Exact(m.Corte1)>=Exact(m.Corte2))||(m.Seq>0)!=(m.Ultimo!="")||m.Seq>0&&m.Primeiro=="")throw new FormatException("campos que se contradizem");return m;
  }
  static string Load(string file){try{return File.ReadAllText(file);}catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;throw new IOException("O arquivo "+Path.GetFileName(file)+" não pôde ser aberto agora. Nada foi escrito. Feche o programa que o usa e tente de novo.");}}
  // One hash for the sequence, the sizes and the bytes of the tables up to those sizes: when any of them is of another export, it is another hash. What is after the sizes does not
  // count, because an export that fell in the middle leaves bytes there.
  static string Proof(Manifest m,Dictionary<string,FileStream> files){
   var b=new StringBuilder("tabelas|"+m.Primeiro+"|"+m.Ultimo+"|"+m.Seq.ToString(CultureInfo.InvariantCulture));var part=new byte[1<<16];
   foreach(var f in Heads.Keys)using(var sha=SHA256.Create()){long left=m.Arquivos[f];b.Append("|"+f+"|"+left.ToString(CultureInfo.InvariantCulture)+"|");files[f].Position=0;while(left>0){int n=files[f].Read(part,0,(int)Math.Min(left,part.Length));if(n==0)return null;sha.TransformBlock(part,0,n,null,0);left-=n;}sha.TransformFinalBlock(part,0,0);b.Append(Convert.ToBase64String(sha.Hash));}
   return History.Hash(b.ToString());
  }
  // What the folder already is, before anything in it changes. Returns the frozen cuts, or null when it is certain that it has none.
  // old = the manifest when it can be believed; why = the reason to write everything again; used = the last division, when it is the only witness of the cuts. A folder is new only when it has none of the files of an export.
  static Frozen Folder(string to,string start,Func<long,HistoryEvent> at,JavaScriptSerializer js,out Manifest old,out string why,out bool fresh,out string used){
   old=null;why=used=null;string raw=null;Func<string,string> path=f=>Path.Combine(to,f);fresh=!Heads.Keys.Concat(new[]{FrozenFile,Book,Ready,Division1,Words}).Any(f=>File.Exists(path(f)));if(fresh)return null;
   if(File.Exists(path(Book))){raw=Load(path(Book));try{old=Manifesto(raw,js);}catch(FormatException e){why="o manifesto não pôde ser lido ("+e.Message+")";}}else why="o manifesto não estava na pasta";
   // The manifest and the report were written by the same export. When only one of them says that there is a study, the other is old or was changed.
   bool study=old!=null&&old.CortesCongelados;string ready=!study&&File.Exists(path(Ready))?Load(path(Ready)):"";bool said=ready.Contains(LearnReport.FrozenLine);
   if(File.Exists(path(FrozenFile))){if(said&&File.Exists(path(Division1)))used=Load(path(Division1));return Cuts(Load(path(FrozenFile)),start,at,old,js);}
   if(old!=null?study:said||raw!=null&&Regex.IsMatch(raw,"CortesCongelados(?!\"\\s*:\\s*false\\b)",RegexOptions.IgnoreCase))throw new IOException("O arquivo "+FrozenFile+" dos cortes congelados sumiu desta pasta. Nada foi escrito. Recoloque o arquivo ou escolha outra pasta.");
   if(said)throw new IOException("O manifesto e o relatório de prontidão desta pasta se contradizem: o relatório diz que os cortes estão congelados, o manifesto diz que não, e o arquivo "+FrozenFile+" não está aqui. Nada foi escrito. Recoloque os arquivos originais ou escolha outra pasta.");
   // Only the manifest that begins a folder comes before the report.
   if((old==null||old.Seq>0)&&!ready.Contains(LearnReport.LooseLine)&&!ready.Contains(LearnReport.NoneLine)&&!ready.Contains(LearnReport.EmptyLine))throw new IOException("Esta pasta tem arquivos de uma exportação anterior, "+(why??"o relatório de prontidão falta ou está incompleto")+", e não há como saber se ela tinha cortes congelados. Nada foi escrito. Recoloque os arquivos que faltam ou escolha outra pasta.");return null;
  }
  static Frozen Cuts(string text,string start,Func<long,HistoryEvent> at,Manifest old,JavaScriptSerializer js){
   Frozen f=null;string flaw="";try{var d=Strict(text,js);f=new Frozen{Primeiro=S(d,"Primeiro"),Ultimo=S(d,"Ultimo"),RegraDivisao=S(d,"RegraDivisao"),Corte1=S(d,"Corte1"),Corte2=S(d,"Corte2"),CongeladoUtc=S(d,"CongeladoUtc"),Selo=Of(d,"Selo") as string,Seq=Whole(d,"Seq")};}catch(FormatException e){flaw=e.Message;}
   if(f==null)throw new IOException("Os cortes congelados desta pasta não podem ser lidos: "+flaw+". Nada foi escrito, para não mudar a divisão do estudo.");
   var end=at(f.Seq);bool other=f.Primeiro!=start||end==null||end.Id!=f.Ultimo;if(other||f.RegraDivisao!=Division)throw new IOException("Esta pasta tem cortes congelados de "+(other?"outros registros":"outra regra de divisão")+". Nada foi escrito. Escolha outra pasta.");
   DateTime? one=Exact(f.Corte1),two=Exact(f.Corte2);if(!one.HasValue||!two.HasValue||!Exact(f.CongeladoUtc).HasValue)throw Broken("há uma data inválida");if(one>=two)throw Broken("o primeiro corte não vem antes do segundo");
   if(old!=null&&old.CortesCongelados){if(old.Corte1!=f.Corte1||old.Corte2!=f.Corte2)throw Broken("as datas são diferentes das que o manifesto guardou");if(old.Primeiro!=f.Primeiro||old.RegraDivisao!=f.RegraDivisao||old.Seq<f.Seq)throw Broken("o manifesto é de outra exportação");}
   if(f.Selo!=f.Seal())throw Broken("o conteúdo mudou depois do congelamento");return f;
  }
  // Without the manifest, the last division written with these cuts still tells where they were. Its times have thousandths of a second.
  static void Same(Frozen f,string division){
   DateTime one=History.Time(f.Corte1),two=History.Time(f.Corte2),at;var ms=TimeSpan.FromMilliseconds(1);foreach(var r in CsvFile.Rows(new StringReader(division)).Skip(1)){
    if(r.Length<3||r[2]!=Train&&r[2]!=Validation&&r[2]!=Test)continue;at=History.Time(r[1]);if(r[2]==Train?at>=one:r[2]==Validation?at+ms<=one||at>=two:at+ms<=two)throw Broken("as datas são diferentes das que a última divisão usou");}
  }
  // A cut is always the time of a sample that existed when it was frozen, and both are inside the time of those samples.
  static void Fits(Frozen f,LearnSet d){
   DateTime one=History.Time(f.Corte1),two=History.Time(f.Corte2);var had=d.Rows.Where(r=>r.Seq<=f.Seq&&r.At!=DateTime.MinValue).Select(r=>r.At).ToArray();
   if(had.Length==0||one<had.Min()||two>had.Max())throw Broken("os cortes estão fora do período das amostras congeladas");if(!had.Contains(one)||!had.Contains(two))throw Broken("não há amostra congelada na hora de um dos cortes");
  }
  // The cuts of a study that already began, for who only reads. It passes through the same door as the export and writes nothing. Null = the folder has no frozen cuts.
  public static Frozen Kept(HistoryStore store,HistoryStore.Cut cut,string folder,out string division){
   Manifest old;string why;bool fresh;division=null;if(!cut.Ready())throw new IOException("Os registros não responderam.");var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};var head=store.Read(null,cut).FirstOrDefault();
   return Folder(folder,head==null?"":head.Id,n=>{var e=n>0?store.Read(null,cut,n-1).FirstOrDefault():null;return e!=null&&e.Seq==n?e:null;},js,out old,out why,out fresh,out division);
  }
  public static void Conferred(Frozen f,string division,LearnSet d){Fits(f,d);if(division!=null)Same(f,division);}
  // Which record a line of a table came from: its first cells, as Write puts them there.
  static IEnumerable<string> Lines(HistoryEvent e){
   if(e.Type==LearnSchema.Sample){yield return "amostras.csv|"+e.Id;yield return "indicadores.csv|"+e.Id;}else if(e.Type==LearnSchema.Outcome)yield return "resultados.csv|"+e.Text("amostra");else if(e.Type==LearnSchema.Coverage)yield return "cobertura.csv|"+e.At;
  }
  // The first table of the folder with a line that the program no longer has, or null. The end of a table that was cut in the middle of a line is not a record.
  static string Alone(HistoryStore store,HistoryStore.Cut cut,string to){
   var had=new HashSet<string>(StringComparer.Ordinal);foreach(var e in store.Read(null,cut))foreach(var k in Lines(e))had.Add(k);
   foreach(var f in Heads.Keys){
    var file=new FileInfo(Path.Combine(to,f));if(!file.Exists||file.Length==0)continue;
    try{using(var x=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){x.Position=x.Length-1;bool whole=x.ReadByte()==10;x.Position=0;int col=f=="amostras.csv"?1:0;string bad=null;
     using(var w=new StreamReader(x))foreach(var row in CsvFile.Rows(w).Skip(1)){if(bad!=null)return f;if(row.Length<=col||!had.Contains(f+"|"+row[col])){bad=f;if(whole||row.Any(c=>c.Contains("\n")))return f;}}}
    }catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;throw new IOException("O arquivo "+f+" não pôde ser aberto agora. Nada foi escrito. Feche o programa que o usa e tente de novo.");}
   }return null;
  }
  // Writes what is new since the last export to the same folder. A file that was cut makes it write everything again, and it says so. Lines that the program no longer has are never erased.
  // freeze = keep from now on the cuts that this export finds.
  public static string Export(HistoryStore store,string to,out LearnSet set,bool freeze=false){
   var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};string why,used;bool fresh;Manifest old;var cut=store.Mark();if(!cut.Ready())throw new IOException("Os registros não responderam.");
   var head=store.Read(null,cut).FirstOrDefault();string start=head==null?"":head.Id;Func<long,HistoryEvent> at=n=>{var e=n>0?store.Read(null,cut,n-1).FirstOrDefault():null;return e!=null&&e.Seq==n?e:null;};var frozen=Folder(to,start,at,js,out old,out why,out fresh,out used);
   // Everything is read and compared before the first file of the folder changes.
   set=frozen==null?Read(store,cut):Read(store,cut,History.Time(frozen.Corte1),History.Time(frozen.Corte2),frozen.Seq);if(frozen!=null){Fits(frozen,set);if(used!=null)Same(frozen,used);}
   // What is frozen now goes through the same door that the next export will use, so a study never begins with cuts that the program refuses later.
   string kept="",seal=null;if(frozen!=null)kept=" Cortes congelados mantidos.";else if(freeze&&set.Unfit()!=null)kept=" Os cortes não foram congelados: "+set.Unfit()+".";
   else if(freeze){frozen=new Frozen{Primeiro=start,Ultimo=at(set.Seq).Id,Seq=set.Seq,RegraDivisao=Division,Corte1=History.Text(set.Cut1.Value),Corte2=History.Text(set.Cut2.Value),CongeladoUtc=History.Text(DateTime.UtcNow)};frozen.Selo=frozen.Seal();seal=js.Serialize(frozen);Fits(Cuts(seal,start,at,null,js),set);kept=" Cortes congelados nesta exportação.";}
   bool shorter=false,mine=false;if(old!=null){
    var end=at(old.Seq);mine=old.Primeiro==start&&(old.Seq==0||end!=null&&end.Id==old.Ultimo);shorter=old.Primeiro==start&&old.Seq>0&&(end==null||end.Id!=old.Ultimo);
    if(old.Exportacao!=ExportVersion||old.Esquema!=LearnSchema.Version)why="a exportação anterior é de outra versão";else if(old.Primeiro!=start||old.Seq>0&&(end==null||end.Id!=old.Ultimo))why="a pasta é de outros registros";
    else if(Heads.Keys.Any(f=>{long n;var file=new FileInfo(Path.Combine(to,f));return !old.Arquivos.TryGetValue(f,out n)||!file.Exists||file.Length<n;}))why="um arquivo anterior foi cortado ou apagado";else if(old.Seq>0&&old.Tabelas==null)why="a exportação anterior não guardou a prova das tabelas";if(why!=null||old.Seq==0)old=null;
   }
   // Tables with lines are made again only from whole records: otherwise the folder may hold the last copy of what the program lost.
   var now=set;Action whole=()=>{if(why!=null&&(shorter||now.Gap)&&Heads.Any(f=>{var x=new FileInfo(Path.Combine(to,f.Key));return x.Exists&&x.Length>Encoding.UTF8.GetByteCount(f.Value)+5;}))throw new IOException("As tabelas desta pasta precisariam ser refeitas, porque "+why+", mas faltam registros no programa, e linhas que só existem aqui seriam perdidas. Nada foi escrito. Guarde esta pasta e exporte para outra"+(frozen==null?".":", levando para ela só uma cópia do "+FrozenFile+"."));};whole();
   // When nothing proves that the folder came from the records of now, as after losing all of them, every line in it must still be in the program.
   string alone=why==null||mine?null:Alone(store,cut,to);if(alone!=null)throw new IOException("A tabela "+alone+" desta pasta tem linhas que não estão nos registros do programa, porque são de outros registros ou porque eles se perderam. Refazer a pasta apagaria essas linhas, e "+why+". Nada foi escrito. Guarde esta pasta e exporte para outra.");
   var m=new Manifest{Exportacao=ExportVersion,Esquema=LearnSchema.Version,Primeiro=start,Ultimo="",RegraAmostra=LearnKeeper.Rule,RegraDivisao=Division};int rows=0;var open=new Dictionary<string,StreamWriter>();var files=new Dictionary<string,FileStream>();
   Action<string,Action<StreamWriter>> put=(name,write)=>{string file=Path.Combine(to,name),tmp=file+".tmp";using(var w=new StreamWriter(tmp,false,new UTF8Encoding(true)))write(w);if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);};
   // A new folder begins with a manifest that says so: if the program falls in the middle, the next export knows that nothing was frozen here.
   Directory.CreateDirectory(to);if(fresh){foreach(var f in Heads.Keys)m.Arquivos[f]=0;m.GeradoUtc=History.Text(DateTime.UtcNow);put(Book,w=>w.Write(js.Serialize(m)));}
   try{
    // All of them open before the first one changes: a file in use by another program stops everything.
    foreach(var f in Heads.Keys)files[f]=new FileStream(Path.Combine(to,f),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read);
    // Going on from the old sequence is only right over the same tables that it ended.
    if(old!=null&&Proof(old,files)!=old.Tabelas){why="as tabelas não são as que o manifesto guardou";old=null;whole();}if(old!=null){m.Seq=old.Seq;m.Ultimo=old.Ultimo;}
    foreach(var f in Heads){var s=files[f.Key];s.SetLength(old==null?0:old.Arquivos[f.Key]);s.Position=s.Length;var w=new StreamWriter(s,new UTF8Encoding(s.Length==0));open[f.Key]=w;if(s.Length==0)w.WriteLine(f.Value);}
    foreach(var e in store.Read(null,cut,m.Seq)){Write(e,open,js);m.Seq=e.Seq;m.Ultimo=e.Id;rows++;}
    foreach(var w in open){w.Value.Flush();((FileStream)w.Value.BaseStream).Flush(true);m.Arquivos[w.Key]=w.Value.BaseStream.Length;}m.Tabelas=Proof(m,files);
   }finally{foreach(var w in open.Values)w.Dispose();foreach(var f in files.Values)f.Dispose();}
   var all=set;if(seal!=null)put(FrozenFile,w=>w.Write(seal));
   all.CutsFrozen=frozen!=null;m.CortesCongelados=frozen!=null;
   // The division is written again each time. Without frozen cuts they walk with the data, and a study must not mix two of them.
   put(Division1,w=>{w.WriteLine("amostra,momento_utc,parte,motivo,grupo,peso,primeira,coorte,tem_resultado");foreach(var r in all.Rows)w.WriteLine(Line(new object[]{r.Id,r.At,r.Part,r.PartWhy,r.Group,Math.Round(r.Weight,6),r.First,r.Cohort,r.Outcomes!=null}));});
   put(Words,w=>{w.WriteLine("campo,grupo,natureza,unidade,descricao");foreach(var f in LearnSchema.Fields)w.WriteLine(Line(new object[]{f.Name,f.Group,LearnField.Label(f.Kind),f.Unit,f.About}));foreach(var a in About)w.WriteLine(Line(a.Split('|')));});
   put(Ready,w=>w.Write(LearnReport.Text(all)));m.Corte1=all.Cut1.HasValue?History.Text(all.Cut1.Value):null;m.Corte2=all.Cut2.HasValue?History.Text(all.Cut2.Value):null;m.GeradoUtc=History.Text(DateTime.UtcNow);m.Problemas=all.Problems;m.Defeitos=all.Flaws;
   m.Aviso="Dados de simulação, sem ordem real. Resultado não é característica: use resultados.csv só como resposta. A parte de teste não deve ser olhada antes da avaliação final.";
   put(Book,w=>w.Write(js.Serialize(m)));return Fmt.Count(rows)+(rows==1?" registro novo":" registros novos")+(why==null?old==null?". Primeira exportação.":". O que já estava na pasta continua valendo.":". Tudo foi escrito de novo: "+why+".")+kept;
  }
  static void Write(HistoryEvent e,Dictionary<string,StreamWriter> to,JavaScriptSerializer js){
   Func<object,object> json=o=>o==null?null:new FullText(js.Serialize(o));
   if(e.Type==LearnSchema.Sample){
    var v=e["valores"] as Dictionary<string,object>;var cells=new List<object>{e.Seq,e.Id,e.At,e["momento"],e["oportunidade"],e["primeira"],e["rede"],e["ca"],e["par"],e["dex"],e["token"],e["criador"],e["cotacao_utc"],e["relogio_atraso_s"],e.Run.Build,e.Run.Engine,e.Run.Session,e.Run.Config,e.Run.Cohort,e["esquema"]};
    cells.AddRange(LearnSchema.Fields.Select(f=>Of(v,f.Name)));cells.AddRange(new[]{json(e["faltam"]),json(e["grupos"]),json(e["carteiras"]),json(e["custos"])});to["amostras.csv"].WriteLine(Line(cells));
    foreach(var r in List(e["estudos"]))to["indicadores.csv"].WriteLine(Line(new object[]{e.Id}.Concat(Reading.Select(k=>Of(r,k)))));
   }else if(e.Type==LearnSchema.Outcome){var all=e["horizontes"] as Dictionary<string,object>;foreach(var h in Horizons){var d=Of(all,h) as Dictionary<string,object>;if(d!=null)to["resultados.csv"].WriteLine(Line(new object[]{e["amostra"],h,e["alerta_min"],e["colapso_cadeia"],e["colapso_cadeia_min"],e["cotacoes_recusadas"],e["respostas_sem_o_par"]}.Concat(Way.Select(k=>Of(d,k)))));}}
   else if(e.Type==LearnSchema.Coverage)to["cobertura.csv"].WriteLine(Line(new object[]{e.At,e["ate_utc"],e.Run.Build,e.Run.Cohort,e["pools_avaliados"],e["em_acompanhamento"],json(e["contagem"])}));
  }
 }

 // What the data are, and what they are not. It describes; it never says that there is enough.
 public static class LearnReport {
  // The export also looks for these lines, to know what a folder without a manifest was.
  public const string FrozenLine="Cortes congelados: dados novos não mudam as partes, os grupos nem os pesos anteriores.",LooseLine="Provisória: os cortes andam com os dados. Um estudo deve congelar os cortes ao começar.",NoneLine="Ainda não é possível: ",EmptyLine="Ainda não há amostras válidas.";
  static string Pc(double part,double all){return all>0?(100*part/all).ToString("0.#",CultureInfo.GetCultureInfo("pt-BR"))+"%":"ND";}
  static double? At(double[] sorted,double q){return sorted.Length==0?(double?)null:sorted[(int)Math.Min(sorted.Length-1,Math.Floor(q*sorted.Length))];}
  static string P(double? v){return v.HasValue?v.Value.ToString("+0.0;-0.0;0.0",CultureInfo.GetCultureInfo("pt-BR"))+"%":"ND";}
  static string Spread(IEnumerable<float?> values){var a=values.Where(v=>v.HasValue).Select(v=>(double)v.Value).OrderBy(v=>v).ToArray();return a.Length==0?"nenhum valor":a.Length+" valores, 5% piores "+P(At(a,.05))+", mediana "+P(At(a,.5))+", 5% melhores "+P(At(a,.95))+", positivos "+Pc(a.Count(x=>x>0),a.Length);}
  static string States(LearnOutcome[] done,int all){return "observado "+Pc(done.Count(o=>o.State=='o'),all)+", parcial "+Pc(done.Count(o=>o.State=='p'),all)+", desconhecido "+Pc(done.Count(o=>o.State=='d'),all)+", ainda sem resultado "+Pc(all-done.Length,all);}
  static string Top(IEnumerable<string> all,int n){var a=all.ToArray();return a.Length==0?"nenhum":string.Join("; ",a.GroupBy(x=>x??"sem informação").OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key,StringComparer.Ordinal).Take(n).Select(g=>Names.Human(g.Key)+" "+Pc(g.Count(),a.Length)));}
  public static string Text(LearnSet d){
   var b=new StringBuilder();var good=d.Rows.Where(r=>r.Flaw==null).ToArray();var first=good.Where(r=>r.First).ToArray();var refused=good.Where(r=>r.Kind==LearnSample.Refused).ToArray();Action<string> title=s=>b.AppendLine().AppendLine(s),line=s=>b.AppendLine("  "+s);
   b.AppendLine("Base de dados para aprendizado, gerado em "+d.Made.ToString("dd/MM/yyyy HH:mm",CultureInfo.InvariantCulture)+" UTC. Esquema "+LearnSchema.Version+", amostra "+LearnKeeper.Rule+", divisão "+LearnSet.Division+".");
   b.AppendLine("Este relatório descreve os dados. Ele não declara que o sistema está pronto para aprendizado de máquina, e nenhuma quantidade sozinha bastaria para isso. Nenhum modelo participa de decisões.");if(good.Length==0){b.AppendLine().AppendLine(EmptyLine);foreach(var x in d.Flaws)line("Descartadas, "+x.Key+": "+x.Value);return b.ToString();}
   var days=good.Select(r=>r.At.Date).Distinct().Count();int hours=good.Select(r=>r.At.Hour).Distinct().Count();
   title("QUANTIDADE");line("Oportunidades únicas (um pool por 125 minutos): "+first.Length);line("Contratos: "+good.Select(r=>r.CA).Distinct().Count()+", grupos independentes: "+d.Groups);line("Entradas simuladas: "+good.Count(r=>r.Kind==LearnSample.Bought)+", aprovações: "+good.Count(r=>r.Kind==LearnSample.Approved)+". O resultado realizado de cada entrada está no histórico permanente, pela mesma posição");
   line("Rejeições registradas: "+refused.Length+", com resultado: "+refused.Count(r=>r.Outcomes!=null)+", com preço em 60 min: "+refused.Count(r=>r.Outcomes!=null&&r.Outcomes[3].State!='d'));line("Período: "+good[0].At.ToString("dd/MM/yyyy HH:mm",CultureInfo.InvariantCulture)+" a "+good[good.Length-1].At.ToString("dd/MM/yyyy HH:mm",CultureInfo.InvariantCulture)+" UTC, "+days+(days==1?" dia":" dias")+" com amostras e "+hours+" das 24 horas do dia");
   // Each part apart. What was left out shows only the reason, and the test shows only its size, or the eyes of whoever builds the model would already have seen the answer.
   var seen=first.Where(r=>r.Part==LearnSet.Train||r.Part==LearnSet.Validation).ToArray();
   foreach(var p in new[]{LearnSet.Train,LearnSet.Validation}){
    var part=seen.Where(r=>r.Part==p).ToArray();title("RESULTADOS "+(p==LearnSet.Train?"DO TREINO":"DA VALIDAÇÃO")+" (primeira amostra de cada oportunidade: "+part.Length+")");if(d.NoDivision!=null){line("Nenhum retorno é mostrado enquanto não há divisão: "+d.NoDivision+".");continue;}
    for(int i=0;i<LearnSet.Horizons.Length;i++){int k=i;var done=part.Where(r=>r.Outcomes!=null).Select(r=>r.Outcomes[k]).ToArray();line(LearnSet.Horizons[i]+" min: "+States(done,part.Length)+". Colapso inferido por duas cotações, sem prova da cadeia: "+done.Count(o=>o.Collapse)+", sem como saber: "+done.Count(o=>!o.Collapse&&o.Doubt)+", preço extremo sem confirmação: "+done.Count(o=>o.Suspect));
     line("   Bruto: "+Spread(done.Select(o=>o.Gross)));line("   Líquido estimado: "+Spread(done.Select(o=>o.Net)));int lost=done.Count(o=>o.Lost&&!o.Net.HasValue);if(lost>0&&done.Any(o=>o.Net.HasValue))line("   Líquido estimado, com o pool sem liquidez contado como perda total: "+Spread(done.Select(o=>o.Lost&&!o.Net.HasValue?(float?)-100:o.Net)));}
   }
   title("FORA DAS ESTATÍSTICAS DE RESULTADO");var o2=good.Where(r=>r.Part==LearnSet.Out).GroupBy(r=>r.PartWhy).Select(g=>g.Key+" "+g.Count()).ToArray();line("Excluídas, com peso zero: "+(o2.Length==0?"nenhuma":string.Join(", ",o2)));line("Reservadas para o teste: "+good.Count(r=>r.Part==LearnSet.Test)+". O resultado delas não é mostrado");
   title("MEDIÇÃO (descrição geral das "+first.Length+" oportunidades válidas, de todas as partes, sem retornos)");for(int i=0;i<LearnSet.Horizons.Length;i++){int k=i;line(LearnSet.Horizons[i]+" min: "+States(first.Where(r=>r.Outcomes!=null).Select(r=>r.Outcomes[k]).ToArray(),first.Length));}
   title("COBERTURA DOS INDICADORES ("+good.Length+" amostras)");foreach(var g in LearnSchema.Fields.GroupBy(f=>f.Group)){line(g.Key.Replace('_',' ')+": "+string.Join(", ",g.Select(f=>{Dictionary<string,int> w;return f.Name.Replace('_',' ')+" "+Pc(good.Length-(d.Absent.TryGetValue(f.Name,out w)?w.Values.Sum():0),good.Length);})));}
   var causes=d.Absent.Values.SelectMany(w=>w).GroupBy(w=>w.Key).Select(g=>new{g.Key,N=g.Sum(x=>x.Value)}).OrderByDescending(x=>x.N).ToArray();line("Por que faltam: "+(causes.Length==0?"nada falta":string.Join(", ",causes.Select(x=>x.Key+" "+Pc(x.N,causes.Sum(c=>c.N))))));
   line("Indicadores da cadeia (estudos em observação): "+(d.Studies.Count==0?"nenhum. As consultas desses estudos vêm desligadas":string.Join(", ",d.Studies.OrderBy(s=>s.Key,StringComparer.Ordinal).Select(s=>s.Key.Replace('_',' ')+" "+Pc(s.Value.Where(x=>x.Key!="desconhecido"&&x.Key!="falha na consulta"&&x.Key!="não consultado").Sum(x=>x.Value),good.Length)))));
   title("QUALIDADE");line("Descartadas pela conferência: "+d.Flaws.Values.Sum()+(d.Flaws.Count==0?"":" ("+string.Join(", ",d.Flaws.Select(x=>x.Key+" "+x.Value))+")"));line("Resultados sem a amostra: "+d.Orphans+". Problemas nos arquivos: "+(d.Problems.Length==0?"nenhum":string.Join("; ",d.Problems)));
   if(d.Coverage.Count>0)line("O que não virou amostra ou foi contado: "+string.Join(", ",d.Coverage.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+" "+x.Value)));
   title("DIVISÃO POR TEMPO");if(d.NoDivision!=null)line(NoneLine+d.NoDivision+".");else{foreach(var p in new[]{LearnSet.Train,LearnSet.Validation,LearnSet.Test}){var x=good.Where(r=>r.Part==p).ToArray();line(p.Replace("validacao","validação")+": "+x.Length+" amostras, "+x.Select(r=>r.Group).Distinct().Count()+" grupos, "+x.Select(r=>r.Cohort).Distinct().Count()+" coortes");}if(new[]{LearnSet.Train,LearnSet.Validation,LearnSet.Test}.Any(p=>!good.Any(r=>r.Part==p)))line("Uma parte ficou vazia: o período é curto demais para separar os resultados de duas horas, ou as amostras dela repetem grupos de uma parte anterior.");line(d.CutsFrozen?FrozenLine:LooseLine);}
   title("DIVERSIDADE E POSSÍVEIS VIESES");line("DEX: "+Top(first.Select(r=>r.Dex),4));line("Primeiro filtro que recusou: "+Top(refused.Select(r=>r.Reason),6));
   var big=good.GroupBy(r=>r.Group).OrderByDescending(g=>g.Count()).First().Count();line("Maior grupo: "+Pc(big,good.Length)+" das amostras. Sem criador conhecido: "+Pc(first.Count(r=>r.Creator==null),first.Length)+", e esses podem estar ligados sem que se saiba. Endereços comuns a muitos contratos, que não ligam ninguém: "+d.CommonCreators);
   var known=first.Where(r=>r.Outcomes!=null&&r.Outcomes[3].State!='d').ToArray();var gone=first.Where(r=>r.Outcomes!=null&&r.Outcomes[3].State=='d').ToArray();line("Sobrevivência, em 60 min: liquidez inicial mediana de "+Fmt.Usd(ReportMath.Median(known.Select(r=>r.Liquidity)))+" quando há preço e de "+Fmt.Usd(ReportMath.Median(gone.Select(r=>r.Liquidity)))+" quando não há. Se forem diferentes, ignorar os desconhecidos distorce o resultado.");
   line("Seleção: só há tokens que o programa encontrou e que tinham preço, liquidez e pool negociável. Curvas e pools sem liquidez ficam contados, sem amostra.");line("Coortes: "+good.Select(r=>r.Cohort).Distinct().Count()+", versões: "+string.Join(", ",good.Select(r=>r.Build).Distinct().OrderBy(x=>x,StringComparer.Ordinal))+". Amostras de coortes diferentes não se misturam sem que isso seja estudado.");
   title("LIMITES PARA UM TREINO FUTURO");foreach(var s in Limits(d,good,seen))line("• "+s);return b.ToString();
  }
  // Facts, with the number beside. Which value is enough is a decision for the study, not for this list.
  static IEnumerable<string> Limits(LearnSet d,LearnRow[] good,LearnRow[] seen){
   if(d.NoDivision!=null)yield return "Não há como separar treino, validação e teste.";else foreach(var p in new[]{LearnSet.Train,LearnSet.Validation,LearnSet.Test}){int n=good.Where(r=>r.Part==p&&r.Outcomes!=null&&r.Outcomes[3].Net.HasValue).Select(r=>r.Group).Distinct().Count();yield return "Grupos independentes com líquido conhecido em 60 min na parte de "+p.Replace("validacao","validação")+": "+n+", para "+LearnSchema.Fields.Length+" campos.";}
   int net=seen.Count(r=>r.Outcomes!=null&&r.Outcomes[3].Net.HasValue);yield return "Líquido conhecido em 60 min: "+Pc(net,seen.Length)+" das oportunidades de treino e validação. O resto não pode ser tratado como zero.";
   int days=good.Select(r=>r.At.Date).Distinct().Count();yield return "Dias diferentes: "+days+". Amostras do mesmo dia repetem o mesmo mercado, então valem menos do que parecem.";
   yield return "O resultado é estimado com os custos configurados. Ninguém enviou ordem, e a execução possível não é prova de venda.";yield return "Colapso inferido vem das cotações. A retirada só é comprovada quando dois operadores da rede concordam, no campo colapso_cadeia, e quase sempre falta.";yield return "Entre duas leituras o preço não foi visto. Máxima e mínima são as observadas.";yield return "Só entrada de valor pequeno. O efeito de uma ordem maior no preço não foi medido.";
  }
 }
}
