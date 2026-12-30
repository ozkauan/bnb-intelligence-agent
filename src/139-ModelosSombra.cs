using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // ---- The models beside the program: which ones exist, which ones a person chose to observe, what they said and what happened later.
 // A prediction is written when the sample was just stored, before its answer exists, and it goes only to this journal: never to the board, to the queue or to a wallet.
 public sealed class ModelBook {
  public const string Trained="modelo_treino",Opened="modelo_teste",Chosen="modelo_shadow",Said="previsao";public const long Quota=104857600L;public const int LateSeconds=240,ObservedLimit=12;
  sealed class Watched {public string Id,Desde;}
  readonly string folder;readonly object gate=new object();readonly List<ModelFile> active=new List<ModelFile>();Dictionary<string,DateTime> since=new Dictionary<string,DateTime>(StringComparer.Ordinal);readonly ModelData reader=new ModelData();int count;long used;DateTime usedAt;
  public readonly HistoryStore Store;public readonly Dictionary<string,int> Counts=new Dictionary<string,int>(StringComparer.Ordinal);public readonly List<string> Faults=new List<string>();
  internal Func<DateTime> Clock=()=>DateTime.UtcNow;public volatile bool On;
  static JavaScriptSerializer Js(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue};}
  public ModelBook(string path){folder=path;Directory.CreateDirectory(path);Store=new HistoryStore(path,2);Store.Open();Load();}
  public string Folder{get{return folder;}}
  string FileOf(string id){return Path.Combine(folder,"modelo-"+id+".json");}
  string ChosenFile{get{return Path.Combine(folder,"observados.json");}}
  static void Put(string file,string text){string tmp=file+".tmp";File.WriteAllText(tmp,text,new UTF8Encoding(false));if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);}
  // A file that can't be believed is told and left alone. It is never repaired and never used.
  void Load(){
   var list=new Watched[0];try{if(File.Exists(ChosenFile))list=Js().Deserialize<Watched[]>(File.ReadAllText(ChosenFile))??list;}catch(Exception){Faults.Add("a lista de modelos observados não pôde ser lida, e nenhum está sendo observado");}
   lock(gate){active.Clear();since.Clear();foreach(var x in list.Where(x=>x!=null&&x.Id!=null).Take(ObservedLimit)){try{var m=ModelFile.Parse(File.ReadAllText(FileOf(x.Id)));if(m.Id!=x.Id)throw new InvalidDataException("o arquivo é de outro modelo");Enter(m,History.Time(x.Desde));}catch(Exception e){Faults.Add("modelo "+x.Id+" não carregado: "+e.Message);}}}
  }
  void Enter(ModelFile m,DateTime from){if(m.Uso!=ModelData.Real)throw new InvalidDataException("foi feito com dados sintéticos e nunca observa o mercado real");if(!reader.Accept(m))throw new InvalidDataException("pede um atributo que esta versão não tem");active.Add(m);since[m.Id]=from;}
  public ModelFile[] Observed{get{lock(gate)return active.ToArray();}}
  public DateTime Since(string id){lock(gate){DateTime t;return since.TryGetValue(id,out t)?t:DateTime.MinValue;}}
  public void Save(ModelFile m){Put(FileOf(m.Id),m.Text());}
  public ModelFile[] All(){var l=new List<ModelFile>();foreach(var f in Directory.GetFiles(folder,"modelo-*.json"))try{l.Add(ModelFile.Parse(File.ReadAllText(f)));}catch(Exception){}return l.OrderBy(m=>m.Alvo,StringComparer.Ordinal).ThenBy(m=>m.TreinadoUtc,StringComparer.Ordinal).ToArray();}
  // Only a person calls this. There is no path from a training to the observation without it.
  public void Observe(string id,bool on,RunContext run){
   lock(gate){
    if(on){if(active.Any(m=>m.Id==id))return;if(active.Count>=ObservedLimit)throw new InvalidOperationException("já há "+ObservedLimit+" modelos em observação");Enter(ModelFile.Parse(File.ReadAllText(FileOf(id))),Clock());}else{active.RemoveAll(m=>m.Id==id);since.Remove(id);}
    Put(ChosenFile,Js().Serialize(active.Select(m=>new Watched{Id=m.Id,Desde=History.Text(since[m.Id])}).ToArray()));
   }Note(Chosen,run,new Dictionary<string,object>{{"modelo",id},{"acao",on?"observar":"parar"}});
  }
  public void Note(string type,RunContext run,Dictionary<string,object> data){Store.Add(new HistoryEvent{Type=type,At=History.Text(Clock()),Run=(run??new RunContext()).Copy(),Data=data});}
  void Count(string what){lock(Counts)LearnSet.Add(Counts,what);}
  // Runs in the background task of the learning data, for each record that was just stored. It asks nothing to anybody.
  public void Hear(HistoryEvent e){
   if(!On||e.Type!=LearnSchema.Sample)return;lock(gate){
    if(active.Count==0)return;var now=Clock();double late=(now-e.When).TotalSeconds;if(late>LateSeconds||late<-LearnKeeper.ClockJump){Count("sem previsão: a amostra não era de agora");return;}
    if(now-usedAt>TimeSpan.FromMinutes(5)||now<usedAt){usedAt=now;used=Store.Disk();}if(used>=Quota){Count("sem previsão: limite de espaço");return;}
    if(LearnSet.Flaw(e)!=null){Count("sem previsão: "+LearnSet.Flaw(e));return;}reader.Leaks.Clear();var r=reader.Read(e);if(reader.Leaks.Count>0){Count("sem previsão: atributo sem hora válida");return;}
    var said=new List<object>();foreach(var m in active){string no=m.Refuses(r);if(no!=null){Count("sem previsão: "+no);continue;}var a=m.Answer(r);said.Add(new Dictionary<string,object>{{"modelo",m.Id},{"p",Math.Round(a.P,6)},{"ref",Math.Round(a.Reference,6)},{"resposta",a.Says},{"motivo",a.Why},{"distancia",Math.Round(a.Distance,4)}});Count(a.Says==ModelFile.Silent?"abstenções":"respostas");}
    if(said.Count==0)return;Count("amostras com previsão");count++;Store.Add(new HistoryEvent{Type=Said,At=History.Text(now),Run=e.Run.Copy(),Id=History.Hash("previsao|"+e.Id+"|"+string.Join(",",active.Select(m=>m.Id))),Data=new Dictionary<string,object>{{"amostra",e.Id},{"amostra_utc",e.At},{"modelos",said.ToArray()}}});
   }
  }
  // How many times a test with these cuts was already opened for this question, by any model.
  public int Openings(string target,string cuts){int n=0;foreach(var e in Store.Read())if(e.Type==Opened&&e.Text("alvo")==target&&e.Text("cortes")==cuts)n++;return n;}
  public int Trainings(string cuts){return Store.Read().Count(e=>e.Type==Trained&&e.Text("cortes")==cuts);}
  public HashSet<string> Predicted(string target){var all=new HashSet<string>(StringComparer.Ordinal);foreach(var e in Store.Read())if(e.Type==Said&&Entries(e).Any(x=>Text(x,"modelo").StartsWith(target+"-",StringComparison.Ordinal)))all.Add(e.Text("amostra"));return all;}
  static IEnumerable<Dictionary<string,object>> Entries(HistoryEvent e){var a=e["modelos"] as System.Collections.IEnumerable;return a==null?new Dictionary<string,object>[0]:a.OfType<Dictionary<string,object>>();}
  static string Text(Dictionary<string,object> d,string k){object v;return d.TryGetValue(k,out v)?Convert.ToString(v,CultureInfo.InvariantCulture)??"":"";}
  static double Num(Dictionary<string,object> d,string k){return Convert.ToDouble(d[k],CultureInfo.InvariantCulture);}

  // ---- What happened later, and whether the model still works
  public sealed class Health {public ModelFile Model;public DateTime Since;public int Predictions,Waiting,Unknown,Relatives,Different;public ModelMeasure Measure;public double Expected,Z;public Dictionary<string,double> Drift=new Dictionary<string,double>();public string State,Why;}
  public const int EnoughGroups=50,EnoughEvents=10,EnoughForDrift=200;public const double DriftLimit=.25;
  // The numbers are the ones written at the time. They are made again from the stored sample only to be compared: a difference would be a defect.
  public List<Health> Judge(ModelData d){
   var by=new Dictionary<string,List<KeyValuePair<ModelRow,ModelAnswer>>>(StringComparer.Ordinal);
   foreach(var e in Store.Read())if(e.Type==Said){var r=d.Find(e.Text("amostra"));if(r==null)continue;foreach(var x in Entries(e)){string id=Text(x,"modelo");List<KeyValuePair<ModelRow,ModelAnswer>> l;if(!by.TryGetValue(id,out l))by[id]=l=new List<KeyValuePair<ModelRow,ModelAnswer>>();l.Add(new KeyValuePair<ModelRow,ModelAnswer>(r,new ModelAnswer{P=Num(x,"p"),Reference=Num(x,"ref"),Distance=Num(x,"distancia"),Says=Text(x,"resposta"),Why=Text(x,"motivo")}));}}
   var to=new List<Health>();foreach(var m in Observed){
    var h=new Health{Model=m,Since=Since(m.Id)};to.Add(h);List<KeyValuePair<ModelRow,ModelAnswer>> l;if(!by.TryGetValue(m.Id,out l)){h.State="sem previsões";h.Why="nenhuma amostra nova desde o início da observação";continue;}
    h.Predictions=l.Count;int k=Array.FindIndex(ModelTarget.All,t=>t.Key==m.Alvo);d.Accept(m);foreach(var x in l)if(Math.Abs(m.Answer(x.Key).P-x.Value.P)>1e-4)h.Different++;
    // A relative of a contract that was in the training is not a new case.
    var old=new HashSet<int>(d.Rows.Where(r=>r.Seq<=m.Seq&&r.Group>0).Select(r=>r.Group));var done=l.Where(x=>x.Key.Answered).ToArray();h.Waiting=l.Count-done.Length;h.Unknown=done.Count(x=>x.Key.Answers[k]<0);h.Relatives=done.Count(x=>x.Key.Answers[k]>=0&&old.Contains(x.Key.Group));
    var good=done.Where(x=>x.Key.Answers[k]>=0&&!old.Contains(x.Key.Group)).OrderBy(x=>x.Key.At).ToArray();var rows=good.Select(x=>x.Key).ToArray();var said=good.Select(x=>x.Value).ToArray();var y=rows.Select(r=>(int)r.Answers[k]).ToArray();var w=ModelMath.Weights(rows);
    h.Measure=ModelTrainer.Measure(rows,y,w,said.Select(a=>a.P).ToArray(),said.Select(a=>a.Reference).ToArray(),said,m.ForaDaAmostra.Taxa);double sum=0,var=0,got=0;for(int i=0;i<y.Length;i++){sum+=w[i]*said[i].P;var+=w[i]*said[i].P*(1-said[i].P);got+=w[i]*y[i];}h.Expected=w.Sum()>0?sum/w.Sum():0;h.Z=var>0?(got-sum)/Math.Sqrt(var):0;
    var last=l.Select(x=>x.Key).OrderBy(r=>r.At).Reverse().Take(1000).ToArray();if(last.Length>=EnoughForDrift)foreach(var x in m.Entradas){var share=new double[x.Fracoes.Length];foreach(var r in last)share[x.Band(r.Value(x.From))]+=1.0/last.Length;h.Drift[x.Nome]=Math.Round(ModelMath.Drift(x.Fracoes,share),3);}
    Verdict(h);
   }return to;
  }
  static void Verdict(Health h){
   var m=h.Measure;var moved=h.Drift.Where(x=>x.Value>DriftLimit).OrderByDescending(x=>x.Value).ToArray();string drift=moved.Length==0?null:"mudou a distribuição de "+string.Join(", ",moved.Take(4).Select(x=>x.Key));
   if(h.Different>0){h.State="defeito";h.Why=h.Different+" previsões não se repetem a partir da amostra guardada";return;}
   if(m.Grupos<EnoughGroups||m.GruposComEvento<EnoughEvents||m.GruposSemEvento<EnoughEvents){h.State=drift==null?"poucos resultados":"atenção";h.Why=(drift==null?"":drift+". ")+m.Grupos+" grupos novos com resposta, "+m.GruposComEvento+" com o evento. O mínimo para julgar é "+EnoughGroups+", com "+EnoughEvents+" de cada caso";return;}
   if(m.TemIntervalo&&m.DiferencaDe>0){h.State="deteriorado";h.Why="está pior do que a regra simples, com intervalo inteiro acima de zero";return;}
   if(Math.Abs(h.Z)>3&&m.Ece-m.EceAcaso>.02){h.State="deteriorado";h.Why="esperava "+P(100*h.Expected)+" de eventos e houve "+P(100*m.Taxa);return;}
   if(drift!=null){h.State="atenção";h.Why=drift;return;}if(Math.Abs(h.Z)>2){h.State="atenção";h.Why="a frequência se afasta do previsto";return;}if(m.ForaDoConhecidoPct>10){h.State="atenção";h.Why=P(m.ForaDoConhecidoPct)+" das amostras são diferentes do treino";return;}
   h.State="estável";h.Why="nenhum sinal de deterioração";
  }
  static string P(double v){return v.ToString("0.#",CultureInfo.GetCultureInfo("pt-BR"))+"%";}
  public string State(){
   lock(gate){var b=new StringBuilder("Modelos em observação: "+(On?"ligado":"desligado em Configurações")+". Escolhidos: "+active.Count+". ");foreach(var f in Faults)b.Append("Atenção: ").Append(f).Append(". ");if(Store.Issue!=null)b.Append(Store.Issue).Append(' ');lock(Counts)if(Counts.Count>0)b.Append("Desde que o programa abriu: "+string.Join(", ",Counts.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+" "+x.Value))+".");return b.ToString().Trim();}
  }
  public void Close(int ms=10000){Store.Flush(ms);}
 }

 // The offline work, called by a person: training, and the only opening of the test.
 public static class ModelLab {
  // The study is the folder of the exported base, with its frozen cuts. Nothing in its tables changes.
  static ModelData Study(HistoryStore store,string folder,string purpose,long until,out LearnSet.Frozen cuts){
   var mark=store.Mark();string division;cuts=LearnSet.Kept(store,mark,folder,out division);if(cuts==null)throw new IOException("Esta pasta não tem cortes congelados. Use Exportar base e escolha congelar os cortes ao começar o estudo.");
   var d=new ModelData(purpose);var set=LearnSet.Read(store,mark,History.Time(cuts.Corte1),History.Time(cuts.Corte2),cuts.Seq,d.Take,until);LearnSet.Conferred(cuts,division,set);set.CutsFrozen=true;return d.Attach(set);
  }
  static string Key(LearnSet.Frozen c){return c.Corte1+"|"+c.Corte2;}
  public static string Train(HistoryStore store,string folder,ModelBook book,RunContext run,out ModelFile[] made,string purpose=ModelData.Real,Action<string> say=null){
   LearnSet.Frozen cuts;var d=Study(store,folder,purpose,0,out cuts);string to=Path.Combine(folder,"modelos");Directory.CreateDirectory(to);var all=new List<ModelFile>();var no=new Dictionary<string,string>();
   for(int k=0;k<ModelTarget.All.Length;k++){string why;var t=ModelTarget.All[k];var m=ModelTrainer.Train(d,k,out why,say);if(m==null)no[t.Key]=why;else{m.TreinadoUtc=History.Text(DateTime.UtcNow);m.Build=run==null?"":run.Build;book.Save(m);File.WriteAllText(Path.Combine(to,"modelo-"+m.Id+".json"),m.Text(),new UTF8Encoding(false));all.Add(m);}
    book.Note(ModelBook.Trained,run,new Dictionary<string,object>{{"alvo",t.Key},{"modelo",m==null?null:m.Id},{"estado",m==null?"recusado":m.Estado},{"motivo",why},{"dados",d.Identity()},{"cortes",Key(cuts)},{"uso",purpose}});
   }
   if(!book.Store.Flush())throw new IOException("O registro dos treinos não foi gravado.");int times=book.Trainings(Key(cuts))/ModelTarget.All.Length;made=all.ToArray();
   using(var w=new StreamWriter(Path.Combine(to,"atributos.csv"),false,new UTF8Encoding(true)))ModelText.Attributes(w,d);string text=ModelText.Readiness(d)+"\r\n"+ModelText.Trained(all,no,times);File.WriteAllText(Path.Combine(to,"relatorio.txt"),text,new UTF8Encoding(true));return text;
  }
  public static string OpenTest(HistoryStore store,string folder,ModelBook book,string id,RunContext run){
   var m=book.All().FirstOrDefault(x=>x.Id==id);if(m==null)throw new IOException("O modelo não foi encontrado, ou o arquivo dele mudou.");LearnSet.Frozen cuts;var d=Study(store,folder,m.Uso,m.Seq,out cuts);var watched=book.Predicted(m.Alvo);int seen=d.Of(LearnSet.Test).Count(r=>watched.Contains(r.Id));
   int before=book.Openings(m.Alvo,Key(cuts));var got=ModelTrainer.OpenTest(m,d);book.Note(ModelBook.Opened,run,new Dictionary<string,object>{{"modelo",id},{"alvo",m.Alvo},{"cortes",Key(cuts)},{"abertura",before+1},{"ja_vistas_em_shadow",seen},{"perda",got.Perda},{"perda_referencia",got.PerdaReferencia},{"amostras",got.Amostras}});if(!book.Store.Flush())throw new IOException("A abertura do teste não foi registrada, e por isso o resultado não é mostrado.");
   var b=new StringBuilder("TESTE DO MODELO "+id+" ("+m.Titulo+")\r\n");b.AppendLine(before==0&&seen==0?"  Primeira abertura deste teste.":"  Este teste não confirma nada sozinho: "+(before>0?"é a abertura número "+(before+1)+" para esta pergunta":"")+(before>0&&seen>0?", e ":"")+(seen>0?seen+" amostras dele já tinham previsão em Shadow":"")+". É preciso um período novo.");ModelText.Lines(b,got,true);
   string text=b.ToString();File.AppendAllText(Path.Combine(folder,"modelos","teste.txt"),text+"\r\n",new UTF8Encoding(true));return text;
  }
 }

 public static class ModelText {
  static readonly CultureInfo Br=CultureInfo.GetCultureInfo("pt-BR");
  static string Pc(double v){return v<0?"ND":v.ToString("0.#",Br)+"%";}
  static string N(double v){return v.ToString("0.000",Br);}
  static string Part(double a,double b){return b>0?Pc(100*a/b):"ND";}
  public static void Attributes(TextWriter w,ModelData d){
   w.WriteLine("atributo,fonte,natureza,unidade,forma,usado,motivo,cobertura_pct,idade_mediana_s,idade_maior_s");var rows=d.Of(LearnSet.Train);for(int i=0;i<d.Attributes.Count;i++){var a=d.Attributes[i];var ages=rows.Select(r=>r.Age(i)).Where(v=>!float.IsNaN(v)).OrderBy(v=>v).ToArray();
    w.WriteLine(string.Join(",",new object[]{a.Name,a.Group,LearnField.Label(a.Kind),a.Unit,a.Shape,a.Used?"sim":"não",a.Why,rows.Length==0?null:(object)Math.Round(100.0*ages.Length/rows.Length,1),ages.Length==0?null:(object)Math.Round(ages[ages.Length/2],1),ages.Length==0?null:(object)Math.Round(ages[ages.Length-1],1)}.Select(DiagnosticsLog.Cell)));}
  }
  // What the base allows today. It is made with the report of the learning data, without anybody asking.
  public static string Readiness(ModelData d){
   var b=new StringBuilder();Action<string> line=s=>b.AppendLine("  "+s);b.AppendLine("PRONTIDÃO PARA APRENDIZADO SUPERVISIONADO (dados "+(d.Purpose==ModelData.Real?"reais":"sintéticos, só ensaio")+", rede "+d.Network+")");line("Atingir os mínimos permite treinar e julgar. Não prova que um modelo funciona, nem que há lucro.");
   var used=d.Rows.Where(r=>r.Part!=LearnSet.Out).ToArray();line("Amostras na divisão: "+used.Length+" de "+d.Rows.Count+". Coorte: "+(string.IsNullOrEmpty(d.Cohort)?"nenhuma":d.Cohort)+". Regras: atributos "+ModelAttributes.Version+", respostas "+ModelData.Labels+".");
   if(d.Excluded.Count>0)line("Fora: "+string.Join(", ",d.Excluded.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+" "+x.Value))+".");
   line("Sem hora de disponibilidade ou conhecidos depois da amostra: "+(d.Leaks.Count==0?"nenhum valor":string.Join(", ",d.Leaks.Take(6).Select(x=>x.Key+" "+x.Value)))+". Famílias de código de plataforma, que não ligam ninguém: "+d.PlatformFamilies+".");
   if(d.Set==null||d.Set.NoDivision!=null){line("Ainda não há como separar treino, validação e teste: "+(d.Set==null||d.Rows.Count==0?"sem amostras":d.Set.NoDivision)+".");return b.ToString();}
   var open=used.Where(r=>r.Part!=LearnSet.Test).OrderBy(r=>r.At).ToArray();double days=open.Length<2?0:(open[open.Length-1].At-open[0].At).TotalDays;
   for(int k=0;k<ModelTarget.All.Length;k++){
    var needs=ModelTrainer.Needs(d,k);var miss=needs.Where(n=>!n.Ok).ToArray();b.AppendLine();b.AppendLine(ModelTarget.All[k].Title.ToUpper(Br)+": "+(miss.Length==0?"mínimos atingidos":"base insuficiente"));foreach(var n in miss)line("Falta: "+n.Name.ToLower(Br)+". Há "+n.Have+", é preciso "+n.Want+".");
    int yes=open.Count(r=>r.Answers[k]==1),no=open.Count(r=>r.Answers[k]==0),all=open.Count(r=>r.Answered);line("Treino e validação: evento em "+Part(yes,yes+no)+" das respostas conhecidas. Contando as desconhecidas, entre "+Part(yes,all)+" e "+Part(all-no,all)+".");
    var why=open.Where(r=>r.Answered&&r.Answers[k]<0).GroupBy(r=>r.Unknown[k]).OrderByDescending(g=>g.Count()).Take(3).Select(g=>g.Key+" "+g.Count()).ToArray();if(why.Length>0)line("Sem resposta: "+string.Join(", ",why)+".");
    int rare=new[]{1,0}.Min(y=>open.Where(r=>r.Answers[k]==y).Select(r=>r.Group).Distinct().Count());if(miss.Length>0)line(days<2||rare<5?"Ainda não dá para estimar quando os mínimos serão atingidos.":"No ritmo destes "+days.ToString("0.#",Br)+" dias, os mínimos pedem cerca de "+Math.Ceiling(Math.Max(ModelTrainer.WantedDays,ModelTrainer.Wanted/(rare/days*.25*.8))).ToString("0",Br)+" dias de coleta no total. É uma estimativa.");
   }return b.ToString();
  }
  public static void Lines(StringBuilder b,ModelMeasure m,bool answers){
   Action<string> line=s=>b.AppendLine("    "+s);line(m.Amostras+" amostras, "+m.Grupos+" grupos independentes, "+m.GruposComEvento+" com o evento. Frequência "+Pc(100*m.Taxa));if(m.Amostras==0)return;
   line("Perda "+N(m.Perda)+" contra "+N(m.PerdaReferencia)+" da regra simples e "+N(m.PerdaMedia)+" da média. Diferença para a regra "+m.Diferenca.ToString("+0.000;-0.000;0.000",Br)+(m.TemIntervalo?", 95% entre "+m.DiferencaDe.ToString("+0.000;-0.000;0.000",Br)+" e "+m.DiferencaAte.ToString("+0.000;-0.000;0.000",Br):", sem intervalo: só "+m.Blocos+" blocos de quatro horas")+". Negativa é melhor");
   line("Brier "+N(m.Brier)+" contra "+N(m.BrierReferencia)+". Ordenação (AUC) "+(m.Auc<0?"ND":N(m.Auc))+". Erro médio das probabilidades "+(100*m.Ece).ToString("0.0",Br)+" pontos, e o acaso sozinho daria "+(100*m.EceAcaso).ToString("0.0",Br));
   if(answers)line("Respondeu "+Pc(m.RespostasPct)+" e errou "+Pc(m.ErroPct)+" do que respondeu. Alertas em "+Pc(m.SimPct)+" dos casos: "+Pc(m.FalsosEntreAlertasPct)+" dos alertas eram falsos, "+Pc(m.FalsosEntreSemEventoPct)+" dos casos sem evento receberam alerta, e "+Pc(m.RecuperacaoPct)+" dos eventos foram avisados. Fora do conhecido: "+Pc(m.ForaDoConhecidoPct));
   foreach(var x in m.Recortes)line("Só "+x.Nome+": "+x.Grupos+" grupos, "+x.GruposComEvento+" com o evento, perda "+N(x.Perda)+" contra "+N(x.PerdaReferencia)+", AUC "+(x.Auc<0?"ND":N(x.Auc)));
  }
  public static string Trained(List<ModelFile> all,Dictionary<string,string> no,int times){
   var b=new StringBuilder("TREINO (o teste continua fechado)\r\n");b.AppendLine("  Treinos já feitos com estes cortes: "+times+(times>1?". A cada novo treino, a validação vale menos como prova.":"."));foreach(var n in no)b.AppendLine("  "+ModelTarget.Find(n.Key).Title+": não treinado, "+n.Value+".");
   foreach(var m in all){b.AppendLine().AppendLine(m.Titulo.ToUpper(Br)+": "+m.Estado+". Modelo "+m.Id);b.AppendLine("  Escolhido: "+m.Escolha+". Regra simples: "+m.Referencia.Name+".");b.AppendLine("  Perda fora da amostra, dentro do treino: "+string.Join("; ",m.Comparadas.Select(x=>x.Key+" "+x.Value.Replace('.',','))));
    if(m.Pesos.Count>0)b.AppendLine("  O que mais pesa: "+string.Join(", ",m.Pesos.OrderByDescending(x=>Math.Abs(x.Value)).ThenBy(x=>x.Key,StringComparer.Ordinal).Take(6).Select(x=>x.Key.Replace('_',' ')+" "+x.Value.ToString("0.##",Br))));
    b.AppendLine("  Diz não até "+(m.AteNao.HasValue?Pc(100*m.AteNao.Value):"nunca")+" e sim a partir de "+(m.DesdeSim.HasValue?Pc(100*m.DesdeSim.Value):"nunca")+". Entre os dois, abstém-se.");b.AppendLine("  Validação:");Lines(b,m.Validacao,true);foreach(var w in m.Motivos)b.AppendLine("  • "+w);}
   return b.ToString();
  }
  public static string Watched(List<ModelBook.Health> all){
   if(all.Count==0)return "Nenhum modelo em observação.\r\n";var b=new StringBuilder("ACOMPANHAMENTO EM SHADOW\r\n");foreach(var h in all){b.AppendLine().AppendLine(h.Model.Titulo.ToUpper(Br)+": "+h.State+". "+char.ToUpper(h.Why[0],Br)+h.Why.Substring(1)+".");
    b.AppendLine("  Modelo "+h.Model.Id+", "+h.Model.Estado+", observado desde "+h.Since.ToString("dd/MM/yyyy HH:mm",CultureInfo.InvariantCulture)+" UTC. Previsões: "+h.Predictions+", à espera do resultado: "+h.Waiting+", resultado desconhecido: "+h.Unknown+", parentes de contratos do treino, fora da conta: "+h.Relatives+".");if(h.Measure!=null){Lines(b,h.Measure,true);b.AppendLine("    Esperado "+Pc(100*h.Expected)+", ocorrido "+Pc(100*h.Measure.Taxa));}}
   return b.ToString();
  }
 }
}
