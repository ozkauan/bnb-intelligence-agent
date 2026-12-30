using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // ---- Supervised learning, only offline and only observed. Nothing here is read by the engine, by the queue, by the wallets or by the board of readings.
 // REVISAO-P1-APRENDIZADO.md explains the rules. This file turns the stored samples into a table of attributes and answers.

 // One question that a model tries to answer about a pool, with its own time. Two times are two questions, and two chains never share a table.
 public sealed class ModelTarget {
  public const string Collapse="colapso",Exit="saida",Measured="medicao";
  public string Task;public int Minutes;public string Key{get{return Task+"_"+Minutes.ToString(CultureInfo.InvariantCulture);}}
  public string Title{get{return (Task==Collapse?"Colapso da liquidez":Task==Exit?"Saída utilizável":"Resultado mensurável")+" em "+Minutes+" min";}}
  public static readonly ModelTarget[] All=new[]{Collapse,Exit,Measured}.SelectMany(t=>new[]{30,60,120}.Select(m=>new ModelTarget{Task=t,Minutes=m})).ToArray();
  public static ModelTarget Find(string key){return All.FirstOrDefault(t=>t.Key==key);}
 }

 // One attribute and the hour in which it can be known. The hour is never supposed: it is the one that the program registered when the answer of the source arrived.
 public sealed class ModelAttribute {
  public string Name,Group,Unit,Shape,Why;public FieldKind Kind; // Why = the reason to leave it out, or null
  public bool Used{get{return Why==null;}}
 }
 public static class ModelAttributes {
  // A1. Another list, another shape or another meaning needs a new version, and models of versions that differ are never compared as if they were the same.
  public const string Version="A1",Study="estudo:";public const string Plain="direto",Log="log",Signed="log com sinal";
  static readonly Dictionary<string,string> Left=new Dictionary<string,string>(StringComparer.Ordinal){
   {"preco","o número do preço identifica o token e não compara dois tokens"},{"poderes_dono","é texto"},{"estrutura","é texto"},{"narrativa","é texto, sem ganho demonstrado"},{"nota_narrativa","sem ganho demonstrado no estudo 11"}};
  static string Of(string unit){return unit=="%"?Signed:unit=="0 ou 1"||unit=="0 a 1"||unit=="0 a 100"||unit=="razão"?Plain:Log;}
  public static readonly ModelAttribute[] Base=LearnSchema.Fields.Select(f=>{string why;Left.TryGetValue(f.Name,out why);return new ModelAttribute{Name=f.Name,Group=f.Group,Unit=f.Unit,Kind=f.Kind,Shape=Of(f.Unit),Why=why};}).ToArray();
  // The indicators of the other studies have no fixed list. A numeric one becomes an attribute with the name that its study gave.
  public static ModelAttribute OfStudy(string name){return new ModelAttribute{Name=Study+name,Group="estudos",Unit=name.EndsWith("_pct",StringComparison.Ordinal)?"0 a 100":"número",Kind=FieldKind.Estimated,Shape=name.EndsWith("_pct",StringComparison.Ordinal)?Plain:Signed};}
  public static double Bend(string shape,double v){return shape==Log?Math.Log(1+Math.Max(0,v)):shape==Signed?Math.Sign(v)*Math.Log(1+Math.Abs(v)):v;}
 }

 public sealed class ModelRow {
  public string Id,CA,Cohort,Build,Network,Family,Origin,Market,Part=LearnSet.Out,Why;public DateTime At;public long Seq;public int Group;public bool Approved,Blocked,Taxed,Gone,Answered,Linked;
  internal float[] Values,Ages;public sbyte[] Answers=ModelTarget.All.Select(t=>(sbyte)-1).ToArray();public string[] Unknown=new string[ModelTarget.All.Length]; // -1 = the answer is not known, with the reason beside
  public float Value(int i){return i<Values.Length?Values[i]:float.NaN;}
  public float Age(int i){return i<Ages.Length?Ages[i]:float.NaN;}
 }

 // The table. It reads what the learning data stored and changes nothing there.
 public sealed class ModelData {
  public const string Labels="R1",Real="mercado",Rehearsal="ensaio",Synthetic="sintético",Family="familia_codigo";
  // Who may be the source of the price of a real sample. Another name is not a proof that the sample is false, but it is not a proof that it is real either.
  static readonly HashSet<string> Markets=new HashSet<string>(new[]{"DEX Screener","GeckoTerminal","DexPaprika","BNB Chain"},StringComparer.OrdinalIgnoreCase);
  public readonly List<ModelAttribute> Attributes=new List<ModelAttribute>(ModelAttributes.Base);readonly Dictionary<string,int> index=new Dictionary<string,int>(StringComparer.Ordinal);readonly Dictionary<string,ModelRow> byId=new Dictionary<string,ModelRow>(StringComparer.Ordinal);
  public readonly List<ModelRow> Rows=new List<ModelRow>();public readonly Dictionary<string,int> Excluded=new Dictionary<string,int>(StringComparer.Ordinal),Leaks=new Dictionary<string,int>(StringComparer.Ordinal);
  public string Network=LearnSchema.Chain,Purpose=Real,Cohort;public LearnSet Set;public int PlatformFamilies;public string FirstId="",LastId="";
  public ModelData(string purpose=Real,string network=LearnSchema.Chain){Purpose=purpose;Network=network;for(int i=0;i<Attributes.Count;i++)index[Attributes[i].Name]=i;}
  static object Of(Dictionary<string,object> d,string k){object v;return d!=null&&d.TryGetValue(k,out v)?v:null;}
  static double? N(Dictionary<string,object> d,string k){var v=Of(d,k);return v==null||v is string||v is bool?(double?)null:Convert.ToDouble(v,CultureInfo.InvariantCulture);}
  static string T(Dictionary<string,object> d,string k){return Convert.ToString(Of(d,k),CultureInfo.InvariantCulture);}
  static string Same(string s){return string.IsNullOrEmpty(s)?null:string.Intern(s);}
  int Index(string study){int i;string name=ModelAttributes.Study+study;if(!index.TryGetValue(name,out i)){index[name]=i=Attributes.Count;Attributes.Add(ModelAttributes.OfStudy(study));}return i;}

  // ---- Attributes. The same function serves the training and the Shadow, so the two can never see the same sample in different ways.
  // A value only enters with the hour of its source, and only if that hour is not after the sample. The checks of the learning data already refuse the others: this is the second lock.
  public ModelRow Read(HistoryEvent e){
   var r=new ModelRow{Id=e.Id,Seq=e.Seq,At=e.When,CA=Same(e.Text("ca")),Network=Same(e.Text("rede")),Cohort=Same(e.Run.Cohort),Build=Same(e.Run.Build),Origin=Same(e.Origin),Approved=e.Text("momento")!=LearnSample.Refused};
   var v=e["valores"] as Dictionary<string,object>;var g=e["grupos"] as Dictionary<string,object>;var cost=e["custos"] as Dictionary<string,object>;var seen=new Dictionary<string,DateTime>(StringComparer.Ordinal);
   if(g!=null)foreach(var x in g){var two=x.Value as System.Collections.IEnumerable;var a=two==null||x.Value is string?new object[0]:two.Cast<object>().ToArray();if(a.Length>1){seen[x.Key]=History.Time(a[1] as string);if(x.Key=="mercado")r.Market=Same(a[0] as string);}}
   r.Blocked=Equals(Of(cost,"alerta"),true);r.Taxed=N(cost,"imposto_compra_usado").HasValue&&N(cost,"imposto_venda_usado").HasValue;
   var values=new List<float>();var ages=new List<float>();Action<int,double,DateTime> put=(i,x,at)=>{while(values.Count<=i){values.Add(float.NaN);ages.Add(float.NaN);}values[i]=(float)x;ages[i]=(float)(r.At-at).TotalSeconds;};
   for(int i=0;i<ModelAttributes.Base.Length;i++){var f=ModelAttributes.Base[i];if(!f.Used)continue;var x=N(v,f.Name);if(!x.HasValue)continue;DateTime at;if(!seen.TryGetValue(f.Group,out at)||at==DateTime.MinValue){LearnSet.Add(Leaks,"sem hora de disponibilidade: "+f.Name);continue;}if(at>r.At){LearnSet.Add(Leaks,"conhecido depois da amostra: "+f.Name);continue;}put(i,x.Value,at);}
   var more=e["estudos"] as System.Collections.IEnumerable;if(more!=null)foreach(var s in more.OfType<Dictionary<string,object>>()){
    if(!N(s,"valor").HasValue&&T(s,"texto").Length==0)continue; // nothing was known, so there is nothing to be known too early
    string name=T(s,"nome");var known=History.Time(T(s,"conhecido"));if(known==DateTime.MinValue||known>r.At){LearnSet.Add(Leaks,(known==DateTime.MinValue?"sem hora de disponibilidade: ":"conhecido depois da amostra: ")+name);continue;}
    if(name==Family)r.Family=Same(T(s,"texto"));if(name=="financiador"&&T(s,"texto").Length>0)r.Linked=true;if(name=="colapso_confirmado_utc"&&T(s,"texto").Length>0)r.Gone=true;var x=N(s,"valor");if(x.HasValue)put(Index(name),x.Value,known);
   }
   r.Linked|=r.Family!=null||e.Text("criador")!="";r.Values=values.ToArray();r.Ages=ages.ToArray();return r;
  }
  public void Take(HistoryEvent e){
   if(e.Seq>0&&FirstId=="")FirstId=e.Id;if(e.Id!="")LastId=e.Id;
   if(e.Type==LearnSchema.Sample){if(byId.ContainsKey(e.Id)||e.When==DateTime.MinValue)return;var r=Read(e);byId[r.Id]=r;Rows.Add(r);}
   else if(e.Type==LearnSchema.Outcome){ModelRow r;if(byId.TryGetValue(e.Text("amostra"),out r)&&!r.Answered)Answer(r,e);}
  }

  // ---- Answers, rule R1. An answer that the source did not give stays unknown: it is never the good case and never the bad one.
  public static void Answer(ModelRow r,HistoryEvent e){
   r.Answered=true;var all=e["horizontes"] as Dictionary<string,object>;var chain=e.Number("colapso_cadeia_min");
   for(int i=0;i<ModelTarget.All.Length;i++){
    var t=ModelTarget.All[i];var d=Of(all,t.Minutes.ToString(CultureInfo.InvariantCulture)) as Dictionary<string,object>;string why=null;int y=-1;
    if(d==null)why="sem o horizonte";else{
     string state=T(d,"estado"),reason=T(d,"motivo"),fall=T(d,"colapso"),exit=T(d,"saida");var left=N(d,"liquidez_pct");bool stopped=reason.Contains("programa estava fechado")||reason.Contains("relógio")||reason.Contains("sem vaga");
     bool fell=fall==LearnTrack.Inferred||chain<=t.Minutes;
     if(t.Task==ModelTarget.Collapse){
      if(r.Gone)why="o colapso já era conhecido na amostra";else if(fell)y=1;else if(state!=LearnHorizon.Unknown&&fall!="suspeita"&&left>LearnTrack.Collapsed*100)y=0;else why=fall=="suspeita"?"uma só leitura de queda":"sem leitura da liquidez na hora";
     }else if(t.Task==ModelTarget.Exit){
      // What was already decided at the moment of the sample is not a prediction. And without the tax only the bad case would have an answer, which would teach that a missing tax is a collapse.
      if(r.Blocked||r.Gone)why="a saída já estava impedida na amostra";else if(!r.Taxed)why="imposto desconhecido na amostra";else if(exit.StartsWith("improvável",StringComparison.Ordinal))y=0;else if(exit==LearnTrack.Possible)y=1;else why="saída não estimada";
     }else{if(stopped)why="o programa não estava acompanhando";else y=state==LearnHorizon.Unknown?0:1;}
    }
    r.Answers[i]=(sbyte)y;r.Unknown[i]=why;
   }
  }

  // ---- Who enters. The division by time comes from the learning data (rule D2). Here leave the samples of another origin, network, cohort or of a family of code already seen.
  public static string OriginFlaw(ModelRow r,string purpose){
   bool made=r.Origin==Synthetic;if(purpose==Rehearsal)return made?null:"dado real fora de um ensaio sintético";
   return made?"dado sintético":r.Origin!=History.Live?"não foi gravada ao vivo":r.Market==null||!Markets.Contains(r.Market)?"fonte de mercado desconhecida":null;
  }
  public ModelData Attach(LearnSet set){
   Set=set;foreach(var x in set.Rows){ModelRow r;if(!byId.TryGetValue(x.Id,out r))continue;r.Part=x.Part;r.Why=x.PartWhy;r.Group=x.Group;}
   foreach(var r in Rows.Where(r=>r.Part!=LearnSet.Out)){string why=OriginFlaw(r,Purpose)??(r.Network!=Network?"outra rede":null);if(why!=null)Drop(r,why);}
   // Rule 4 of the project: samples of two cohorts are not joined. The one with more samples in the training stays.
   var most=Rows.Where(r=>r.Part==LearnSet.Train).GroupBy(r=>r.Cohort??"").OrderByDescending(g=>g.Count()).ThenByDescending(g=>g.Max(r=>r.At)).FirstOrDefault();Cohort=most==null?null:most.Key;
   foreach(var r in Rows.Where(r=>r.Part!=LearnSet.Out&&(r.Cohort??"")!=(Cohort??"")))Drop(r,"outra coorte");Families();
   foreach(var r in Rows.Where(r=>r.Part==LearnSet.Out))LearnSet.Add(Excluded,r.Why??"sem conferência");Rows.Sort((a,b)=>a.At!=b.At?a.At.CompareTo(b.At):a.Seq.CompareTo(b.Seq));return this;
  }
  static void Drop(ModelRow r,string why){r.Part=LearnSet.Out;r.Why=why;}
  // Contracts with the same code are relatives. A family lives in the part where it began, like the groups. A family with many contracts is the template of a platform: it joins nobody.
  // Whether it is one is decided in the first part where the family appears, only with what was known until the end of that part.
  void Families(){
   var began=new Dictionary<string,int>(StringComparer.Ordinal);var common=new HashSet<string>(StringComparer.Ordinal);var contracts=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);var known=new HashSet<string>(StringComparer.Ordinal);var order=new[]{LearnSet.Train,LearnSet.Validation,LearnSet.Test};
   for(int p=0;p<order.Length;p++){
    var mine=Rows.Where(r=>r.Part==order[p]).OrderBy(r=>r.At).ToArray();foreach(var r in mine){known.Add(r.CA);if(r.Family==null)continue;HashSet<string> all;if(!contracts.TryGetValue(r.Family,out all))contracts[r.Family]=all=new HashSet<string>(StringComparer.Ordinal);all.Add(r.CA);}
    foreach(var f in mine.Where(r=>r.Family!=null).Select(r=>r.Family).Distinct().ToArray())if(!began.ContainsKey(f)){began[f]=p;int n=contracts[f].Count;if(n>LearnSet.CommonTokens||known.Count>=100&&n>known.Count*LearnSet.CommonShare)common.Add(f);}
    foreach(var r in mine)if(r.Family!=null&&!common.Contains(r.Family)&&began[r.Family]<p)Drop(r,"a família de código já pertence a uma parte anterior");
    // Inside one part, relatives count as one group.
    var join=new Dictionary<string,int>(StringComparer.Ordinal);var up=new Dictionary<int,int>();Func<int,int> root=null;root=x=>{int y;while(up.TryGetValue(x,out y))x=y;return x;};
    foreach(var r in mine)if(r.Part!=LearnSet.Out&&r.Family!=null&&!common.Contains(r.Family)){int g;if(!join.TryGetValue(r.Family,out g))join[r.Family]=r.Group;else{int a=root(r.Group),b=root(g);if(a!=b)up[a]=b;}}
    foreach(var r in mine)r.Group=root(r.Group);
   }PlatformFamilies=common.Count;
  }

  public ModelRow[] Of(string part){return Rows.Where(r=>r.Part==part).ToArray();}
  // The samples of a part that have the answer.
  public ModelRow[] Of(string part,int target){return Rows.Where(r=>r.Part==part&&r.Answers[target]>=0).ToArray();}
  // The identity of what was used: the records, the cuts and the rules. Two trainings with the same identity saw the same data.
  public string Identity(){
   return History.Hash(string.Join("|","dados",Purpose,Network,Cohort,LearnSchema.Version,LearnKeeper.Rule,LearnSet.Division,Labels,ModelAttributes.Version,FirstId,LastId,Set.Seq.ToString(CultureInfo.InvariantCulture),Set.Cut1.HasValue?History.Text(Set.Cut1.Value):"",Set.Cut2.HasValue?History.Text(Set.Cut2.Value):""));
  }
  // One pass over the records serves the checks of the learning data and this table.
  public static ModelData Read(HistoryStore store,HistoryStore.Cut cut=null,DateTime? c1=null,DateTime? c2=null,long upTo=0,string purpose=Real,long until=0){var d=new ModelData(purpose);return d.Attach(LearnSet.Read(store,cut,c1,c2,upTo,d.Take,until));}
  public ModelRow Find(string id){ModelRow r;return byId.TryGetValue(id,out r)?r:null;}
  // Prepares a stored model to read samples of this table. False = the model asks for an attribute that this version does not have.
  public bool Accept(ModelFile m){foreach(var x in m.Entradas)if(x.Nome.StartsWith(ModelAttributes.Study,StringComparison.Ordinal))Index(x.Nome.Substring(ModelAttributes.Study.Length));return m.Encoder.Bind(Attributes);}
  internal static ModelData Of(IEnumerable<HistoryEvent> all,DateTime? c1=null,DateTime? c2=null,string purpose=Real){var list=all.ToArray();var d=new ModelData(purpose);foreach(var e in list)d.Take(e);return d.Attach(LearnSet.Of(list,c1,c2));}
 }
}
