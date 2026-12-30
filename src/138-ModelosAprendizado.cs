using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // The same measure in a part of the cases. An advantage that lives only in the easy ones is not an advantage: telling a new pool from an old token is not predicting a collapse.
 public sealed class ModelSlice {public string Nome;public int Grupos,GruposComEvento;public double Perda,PerdaReferencia,Auc;}
 // What was measured in one part of the data. The two ways of counting a false alarm are apart, because they answer different questions.
 public sealed class ModelMeasure {
  public int Amostras,Grupos,GruposComEvento,GruposSemEvento,Blocos;public double Taxa,Perda,PerdaMedia,PerdaReferencia,Brier,BrierReferencia,Auc,Ece,EceAcaso,Diferenca,DiferencaDe,DiferencaAte;public bool TemIntervalo;
  public double RespostasPct,ErroPct,SimPct,FalsosEntreAlertasPct,FalsosEntreSemEventoPct,RecuperacaoPct,ForaDoConhecidoPct; // -1 = there was nothing to divide by
  public ModelSlice[] Recortes=new ModelSlice[0];
 }
 public sealed class ModelAnswer {public double P,Reference,Distance;public string Says,Why;} // Says = sim, não or abstenção
 // One trained model with everything that is needed to repeat it, to judge it and to refuse it. It is a file for reading: nothing of the engine opens it.
 public sealed class ModelFile {
  public const string Version="M1",Yes="sim",No="não",Silent="abstenção",Exploratory="exploratório",Candidate="candidato";
  public string Versao=Version,Id="",Alvo,Titulo,Rede,Coorte,Uso,Estado,Rotulos,Atributos,Esquema,RegraAmostra,RegraDivisao,Dados,Corte1,Corte2,PrimeiroRegistro,UltimoRegistro,TreinadoUtc="",Build="",Escolha;public long Seq;public string[] Motivos=new string[0];public Dictionary<string,string> Comparadas=new Dictionary<string,string>();
  public ModelInput[] Entradas;public ModelCore Modelo,Referencia;public double CalA=1,CalB,RefA=1,RefB,LimiteDistancia,ErroMaximo=.1;public double? AteNao,DesdeSim;public float[][] Prototipos;public ModelMeasure ForaDaAmostra,Validacao;public Dictionary<string,double> Pesos=new Dictionary<string,double>();
  ModelEncoder encoder;internal ModelEncoder Encoder{get{return encoder??(encoder=new ModelEncoder{Inputs=Entradas});}}
  [ScriptIgnore]public ModelTarget Target{get{return ModelTarget.Find(Alvo);}}
  static JavaScriptSerializer Js(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue};}
  sealed class Sealed {public string Selo,Modelo;}
  // The name of a model comes from its content without the hour, so the same data and the same rules give the same name.
  internal void Name(){string at=TreinadoUtc,b=Build;Id="";TreinadoUtc="";Build="";Id=Alvo+"-"+History.Hash("modelo|"+Js().Serialize(this),12);TreinadoUtc=at;Build=b;}
  public string Text(){string body=Js().Serialize(this);return Js().Serialize(new Sealed{Selo=History.Hash("modelo|"+body),Modelo=body});}
  // Throws when the file was cut, changed, or is of another version. A model that is in doubt is not used.
  public static ModelFile Parse(string text){
   Sealed s=null;try{s=Js().Deserialize<Sealed>(text);}catch(Exception){}if(s==null||s.Modelo==null)throw new InvalidDataException("o arquivo do modelo não pode ser lido");if(History.Hash("modelo|"+s.Modelo)!=s.Selo)throw new InvalidDataException("o conteúdo do modelo mudou depois do treino");
   ModelFile m=null;try{m=Js().Deserialize<ModelFile>(s.Modelo);}catch(Exception){}if(m==null||m.Entradas==null||m.Modelo==null||m.Referencia==null||m.Prototipos==null||m.Target==null)throw new InvalidDataException("o arquivo do modelo está incompleto");if(m.Versao!=Version||m.Atributos!=ModelAttributes.Version||m.Rotulos!=ModelData.Labels||m.Esquema!=LearnSchema.Version)throw new InvalidDataException("o modelo é de outra versão das regras");return m;
  }
  public double Raw(double[] x,bool approved){return Modelo.Score(x,approved);}
  public double Probability(double[] x,bool approved){return ModelMath.Sigmoid(CalA*Modelo.Score(x,approved)+CalB);}
  public double ReferenceOf(double[] x,bool approved){return ModelMath.Sigmoid(RefA*Referencia.Score(x,approved)+RefB);}
  // The mean distance to the five nearest prototypes. leave = a group that does not count, for the threshold of the training.
  internal static double Distance(float[] shape,IList<float[]> all,Func<int,bool> skip=null){var near=new double[5];for(int k=0;k<5;k++)near[k]=double.MaxValue;int n=0;for(int i=0;i<all.Count;i++){if(skip!=null&&skip(i))continue;double d=ModelEncoder.Gower(shape,all[i]);n++;for(int k=0;k<5;k++)if(d<near[k]){for(int j=4;j>k;j--)near[j]=near[j-1];near[k]=d;break;}}n=Math.Min(5,n);return n==0?1:near.Take(n).Sum()/n;}
  // Why this sample is not for this model, or null.
  public string Refuses(ModelRow r){return r.Network!=Rede?"outra rede":(r.Cohort??"")!=(Coorte??"")?"outra coorte":ModelData.OriginFlaw(r,Uso);}
  public ModelAnswer Answer(ModelRow r){
   var x=Encoder.Encode(r);var a=new ModelAnswer{P=Probability(x,r.Approved),Reference=ReferenceOf(x,r.Approved),Distance=Distance(Encoder.Shape(r),Prototipos)};
   if(a.Distance>LimiteDistancia){a.Says=Silent;a.Why="diferente do que o treino conheceu";}else if(AteNao.HasValue&&a.P<=AteNao)a.Says=No;else if(DesdeSim.HasValue&&a.P>=DesdeSim)a.Says=Yes;else{a.Says=Silent;a.Why=AteNao.HasValue||DesdeSim.HasValue?"sem confiança suficiente":"nenhuma faixa atingiu o erro máximo na validação";}return a;
  }
 }

 // One condition of the readiness, with the number that exists and the number that is wanted.
 public sealed class ModelNeed {public string Name,Have,Want;public bool Ok;public double Got,Goal;}

 public static class ModelTrainer {
  public const int LeastToFit=20,Wanted=100,WantedDays=14,Folds=4,PrototypeLimit=400;
  static readonly KeyValuePair<string,double>[] Candidates={C(ModelCore.Constant,0),C(ModelCore.Agent,0),C(ModelCore.Rule,0),C(ModelCore.Linear,300),C(ModelCore.Linear,100),C(ModelCore.Linear,30),C(ModelCore.Linear,10),C(ModelCore.Trees,20),C(ModelCore.Trees,60)};
  static KeyValuePair<string,double> C(string f,double c){return new KeyValuePair<string,double>(f,c);}
  static int Events(ModelRow[] rows,int target,int y){return rows.Where(r=>r.Answers[target]==y).Select(r=>r.Group).Distinct().Count();}
  static int Days(ModelRow[] rows){return rows.Select(r=>r.At.Date).Distinct().Count();}
  // ---- What is missing for a model of this question to be more than an exercise. The numbers are minimums, and reaching them proves nothing by itself.
  // 100 cases with the event and 100 without it are the usual minimum to judge a probability outside the sample where it was made. Below that the measure moves too much.
  public static List<ModelNeed> Needs(ModelData d,int target){
   var l=new List<ModelNeed>();Action<string,double,double> least=(name,have,want)=>l.Add(new ModelNeed{Name=name,Got=have,Goal=want,Have=have.ToString("0",CultureInfo.InvariantCulture),Want="pelo menos "+want.ToString("0",CultureInfo.InvariantCulture),Ok=have>=want});
   bool cut=d.Set!=null&&d.Set.NoDivision==null;l.Add(new ModelNeed{Name="Cortes de tempo congelados",Have=d.Set!=null&&d.Set.CutsFrozen?"sim":"não",Want="sim",Ok=d.Set!=null&&d.Set.CutsFrozen});int leaks=d.Leaks.Values.Sum();l.Add(new ModelNeed{Name="Valores sem hora ou conhecidos depois da amostra",Have=leaks.ToString(CultureInfo.InvariantCulture),Want="0",Ok=leaks==0});
   foreach(var p in new[]{LearnSet.Train,LearnSet.Validation}){var rows=cut?d.Of(p,target):new ModelRow[0];string s=p==LearnSet.Train?"Treino":"Validação";least(s+": grupos com o evento",Events(rows,target,1),Wanted);least(s+": grupos sem o evento",Events(rows,target,0),Wanted);}
   // The test only tells whether it is enough: how many events it has is already part of its answer.
   var test=cut?d.Of(LearnSet.Test,target):new ModelRow[0];bool ok=Events(test,target,1)>=Wanted&&Events(test,target,0)>=Wanted;l.Add(new ModelNeed{Name="Teste: grupos com e sem o evento",Have=ok?"atinge":"não atinge",Want="pelo menos "+Wanted+" de cada",Ok=ok});
   var used=d.Rows.Where(r=>r.Part!=LearnSet.Out).ToArray();least("Dias diferentes",Days(used),WantedDays);var seen=used.Where(r=>r.Part!=LearnSet.Test).ToArray();double known=seen.Length==0?0:100.0*seen.Count(r=>r.Answers[target]>=0)/seen.Length;l.Add(new ModelNeed{Name="Amostras com resposta conhecida",Got=known,Goal=50,Have=known.ToString("0",CultureInfo.InvariantCulture)+"%",Want="pelo menos 50%",Ok=known>=50});
   // Without a creator, a funder or a family, relatives look independent, and copies made by the same person fall on both sides of the cut.
   double linked=used.Length==0?0:100.0*used.Count(r=>r.Linked)/used.Length;l.Add(new ModelNeed{Name="Amostras com criador, financiador ou família de código conhecidos",Got=linked,Goal=50,Have=linked.ToString("0",CultureInfo.InvariantCulture)+"%",Want="pelo menos 50%",Ok=linked>=50});return l;
  }

  sealed class Part {public ModelRow[] Rows;public int[] Y;public double[] W;public bool[] Approved;public double[][] X;}
  static Part Make(ModelRow[] rows,int target,ModelEncoder e){return new Part{Rows=rows,Y=rows.Select(r=>(int)r.Answers[target]).ToArray(),W=ModelMath.Weights(rows),Approved=rows.Select(r=>r.Approved).ToArray(),X=rows.Select(e.Encode).ToArray()};}
  static double Mean(double[] v,double[] w){double a=0,b=0;for(int i=0;i<v.Length;i++){a+=v[i]*w[i];b+=w[i];}return b>0?a/b:double.NaN;}

  // Returns null and says why when there is not even enough to fit.
  // The parts have different jobs. Training: fits, chooses the family and calibrates, always by predictions of a later time. Validation: sets when the model answers and compares it with the
  // simple rule. Test: closed. Only OpenTest reads it, and the opening stays registered.
  public static ModelFile Train(ModelData d,int target,out string refused,Action<string> say=null){
   refused=null;var t=ModelTarget.All[target];if(d.Set==null||d.Set.NoDivision!=null){refused="não há divisão por tempo: "+(d.Set==null?"sem amostras":d.Set.NoDivision);return null;}if(!d.Set.CutsFrozen){refused="os cortes não estão congelados, e o treino mudaria com os dados novos";return null;}
   if(d.Leaks.Count>0){refused="há valores sem hora ou conhecidos depois da amostra: "+string.Join(", ",d.Leaks.Keys.Take(3));return null;}
   var rows=d.Of(LearnSet.Train,target);var later=d.Of(LearnSet.Validation,target);foreach(var p in new[]{new{N="treino",R=rows},new{N="validação",R=later}})foreach(int y in new[]{1,0})if(Events(p.R,target,y)<LeastToFit){refused="grupos "+(y==1?"com":"sem")+" o evento na parte de "+p.N+": "+Events(p.R,target,y)+", e o ajuste exige "+LeastToFit;return null;}
   // Predictions of each candidate for samples later than the ones it learned from. Relatives and samples whose answer was still open stay out.
   var score=Candidates.Select(c=>new double[rows.Length]).ToArray();var known=new bool[rows.Length];var reach=TimeSpan.FromMinutes(LearnTrack.EndMinutes);
   for(int f=0;f<Folds;f++){
    int from=(int)(rows.Length*(.4+.15*f)),to=f==Folds-1?rows.Length:(int)(rows.Length*(.4+.15*(f+1)));if(from>=rows.Length)break;var start=rows[from].At;var past=rows.Take(from).Where(r=>r.At+reach<start).ToArray();var groups=new HashSet<int>(past.Select(r=>r.Group));if(Events(past,target,1)<5||Events(past,target,0)<5)continue;
    var next=Enumerable.Range(from,to-from).Where(i=>!groups.Contains(rows[i].Group)).ToArray();if(next.Length==0)continue;var e=ModelEncoder.Fit(past,d.Attributes);var a=Make(past,target,e);var x=next.Select(i=>e.Encode(rows[i])).ToArray();
    for(int c=0;c<Candidates.Length;c++){var m=ModelMath.Fit(Candidates[c].Key,Candidates[c].Value,a.X,a.Y,a.W,a.Approved);for(int i=0;i<next.Length;i++)score[c][next[i]]=m.Score(x[i],rows[next[i]].Approved);}foreach(int i in next)known[i]=true;if(say!=null)say(t.Title+": período "+(f+1)+" de "+Folds);
   }
   var at=Enumerable.Range(0,rows.Length).Where(i=>known[i]).ToArray();var seen=at.Select(i=>rows[i]).ToArray();if(Events(seen,target,1)<LeastToFit/2||Events(seen,target,0)<LeastToFit/2){refused="o treino é curto demais para separar períodos dentro dele";return null;}
   var y1=seen.Select(r=>(int)r.Answers[target]).ToArray();var w1=ModelMath.Weights(seen);var losses=score.Select(s=>at.Select((i,k)=>ModelMath.Loss(ModelMath.Sigmoid(s[i]),y1[k])).ToArray()).ToArray();var mean=losses.Select(l=>Mean(l,w1)).ToArray();
   int best=Array.IndexOf(mean,mean.Min());// The simplest one that is not worse than the best by more than one standard error, measured in blocks of four hours.
   int pick=Enumerable.Range(0,Candidates.Length).First(c=>c==best||mean[c]-mean[best]<=Error(losses[c],losses[best],w1,seen));int simple=Enumerable.Range(0,3).OrderBy(c=>mean[c]).First();
   var enc=ModelEncoder.Fit(rows,d.Attributes);var all=Make(rows,target,enc);
   var o=new ModelFile{Alvo=t.Key,Titulo=t.Title,Rede=d.Network,Coorte=d.Cohort,Uso=d.Purpose,Rotulos=ModelData.Labels,Atributos=ModelAttributes.Version,Esquema=LearnSchema.Version,RegraAmostra=LearnKeeper.Rule,RegraDivisao=LearnSet.Division,Dados=d.Identity(),Corte1=History.Text(d.Set.Cut1.Value),Corte2=History.Text(d.Set.Cut2.Value),PrimeiroRegistro=d.FirstId,UltimoRegistro=d.LastId,Seq=d.Set.Seq,Entradas=enc.Inputs};
   o.Modelo=ModelMath.Fit(Candidates[pick].Key,Candidates[pick].Value,all.X,all.Y,all.W,all.Approved);o.Referencia=ModelMath.Fit(Candidates[simple].Key,Candidates[simple].Value,all.X,all.Y,all.W,all.Approved);
   for(int c=0;c<Candidates.Length;c++)o.Comparadas[new ModelCore{Familia=Candidates[c].Key,Config=Candidates[c].Value}.Name]=mean[c].ToString("0.0000",CultureInfo.InvariantCulture);
   o.Escolha=o.Modelo.Name+(pick==best?": a menor perda fora da amostra":": a mais simples a menos de um erro padrão da melhor, "+new ModelCore{Familia=Candidates[best].Key,Config=Candidates[best].Value}.Name);
   var raw=at.Select(i=>score[pick][i]).ToArray();var rawRef=at.Select(i=>score[simple][i]).ToArray();if(o.Modelo.Familia!=ModelCore.Constant)ModelMath.Platt(raw,y1,w1,out o.CalA,out o.CalB);if(o.Referencia.Familia!=ModelCore.Constant)ModelMath.Platt(rawRef,y1,w1,out o.RefA,out o.RefB);
   Prototypes(o,rows);double[] out1=raw.Select(s=>ModelMath.Sigmoid(o.CalA*s+o.CalB)).ToArray(),out2=rawRef.Select(s=>ModelMath.Sigmoid(o.RefA*s+o.RefB)).ToArray();o.ForaDaAmostra=Measure(seen,y1,w1,out1,out2,null,Mean(all.Y.Select(v=>(double)v).ToArray(),all.W));
   if(o.Modelo.Pesos!=null)for(int k=0;k<o.Modelo.Pesos.Length;k++)o.Pesos[enc.Column(k)]=Math.Round(o.Modelo.Pesos[k],3);else if(o.Modelo.Arvores!=null)foreach(var x in o.Modelo.Arvores)foreach(int k in new[]{x.A,x.B,x.C})if(k>=0){double v;o.Pesos.TryGetValue(enc.Column(k),out v);o.Pesos[enc.Column(k)]=v+1;}
   Doors(o,later,target,out1);o.Validacao=On(o,later,target);State(o,d,target);o.Name();return o;
  }
  static double Error(double[] a,double[] b,double[] w,ModelRow[] rows){var g=Enumerable.Range(0,a.Length).GroupBy(i=>rows[i].At.Ticks/TimeSpan.TicksPerHour/4).Select(x=>new{D=x.Sum(i=>w[i]*(a[i]-b[i])),W=x.Sum(i=>w[i])}).ToArray();double W=g.Sum(x=>x.W);if(g.Length<2||W<=0)return 0;double m=g.Sum(x=>x.D)/W;return Math.Sqrt(g.Sum(x=>(x.D-m*x.W)*(x.D-m*x.W))*g.Length/(g.Length-1.0))/W;}
  static void Prototypes(ModelFile o,ModelRow[] rows){
   var one=rows.GroupBy(r=>r.Group).Select(g=>g.First()).OrderBy(r=>r.At).ThenBy(r=>r.Seq).ToArray();int n=Math.Min(PrototypeLimit,one.Length);var keep=Enumerable.Range(0,n).Select(i=>one[(int)((long)i*one.Length/n)]).ToArray();o.Prototipos=keep.Select(o.Encoder.Shape).ToArray();
   var far=Enumerable.Range(0,n).Select(i=>ModelFile.Distance(o.Prototipos[i],o.Prototipos,j=>j==i)).OrderBy(v=>v).ToArray();o.LimiteDistancia=far[(int)Math.Min(n-1,Math.Floor(.99*n))];
  }
  // When the model answers. The steps come from the training and are walked from the surest to the least sure, and the walk ends at the first one that fails: that way many
  // steps can be tried and the promise of error still holds. A side that never passes stays silent.
  static void Doors(ModelFile o,ModelRow[] later,int target,double[] trained){
   var sorted=trained.OrderBy(v=>v).ToArray();var steps=Enumerable.Range(1,20).Select(i=>sorted[Math.Min(sorted.Length-1,sorted.Length*i/20)]).Distinct().ToArray();var x=later.Select(o.Encoder.Encode).ToArray();var p=later.Select((r,i)=>o.Probability(x[i],r.Approved)).ToArray();var inside=later.Select(r=>ModelFile.Distance(o.Encoder.Shape(r),o.Prototipos)<=o.LimiteDistancia).ToArray();
   Func<Func<double,bool>,int,double[]> count=(take,bad)=>{var mine=Enumerable.Range(0,later.Length).Where(i=>inside[i]&&take(p[i])).ToArray();var w=ModelMath.Weights(mine.Select(i=>later[i]).ToArray());double n=0,e=0;for(int k=0;k<mine.Length;k++){n+=w[k];if(later[mine[k]].Answers[target]==bad)e+=w[k];}return new[]{n,e};};
   const double few=30;o.AteNao=null;foreach(double s in steps){var c=count(v=>v<=s,1);if(c[0]<few)continue;if(ModelMath.Upper(c[1],c[0])>o.ErroMaximo)break;o.AteNao=s;}
   o.DesdeSim=null;foreach(double s in steps.Reverse()){var c=count(v=>v>=s,0);if(c[0]<few)continue;if(ModelMath.Upper(c[1],c[0])>o.ErroMaximo)break;o.DesdeSim=s;}
   if(o.AteNao>=o.DesdeSim){double half=(o.AteNao.Value+o.DesdeSim.Value)/2;o.AteNao=half-1e-9;o.DesdeSim=half;}
  }
  internal static ModelMeasure On(ModelFile o,ModelRow[] rows,int target){
   var a=rows.Select(o.Answer).ToArray();return Measure(rows,rows.Select(r=>(int)r.Answers[target]).ToArray(),ModelMath.Weights(rows),a.Select(v=>v.P).ToArray(),a.Select(v=>v.Reference).ToArray(),a,o.ForaDaAmostra==null?double.NaN:o.ForaDaAmostra.Taxa);
  }
  static double Pct(double a,double b){return b>0?Math.Round(100*a/b,2):-1;}
  public const string NewPools="pools com até 60 min",Unlike="metade menos parecida com o treino";static readonly int Age=Array.FindIndex(ModelAttributes.Base,x=>x.Name=="idade_pool");
  internal static ModelMeasure Measure(ModelRow[] rows,int[] y,double[] w,double[] p,double[] q,ModelAnswer[] said,double average){
   int n=rows.Length;var m=new ModelMeasure{Amostras=n,Grupos=rows.Select(r=>r.Group).Distinct().Count(),GruposComEvento=Enumerable.Range(0,n).Where(i=>y[i]==1).Select(i=>rows[i].Group).Distinct().Count(),GruposSemEvento=Enumerable.Range(0,n).Where(i=>y[i]==0).Select(i=>rows[i].Group).Distinct().Count()};if(n==0)return m;
   var a=Enumerable.Range(0,n).Select(i=>ModelMath.Loss(p[i],y[i])).ToArray();var b=Enumerable.Range(0,n).Select(i=>ModelMath.Loss(q[i],y[i])).ToArray();Func<double,double> r4=v=>Math.Round(v,4);
   m.Taxa=r4(Mean(y.Select(v=>(double)v).ToArray(),w));if(double.IsNaN(average))average=m.Taxa;m.Perda=r4(Mean(a,w));m.PerdaReferencia=r4(Mean(b,w));m.PerdaMedia=r4(Mean(y.Select(v=>ModelMath.Loss(Math.Min(.999,Math.Max(.001,average)),v)).ToArray(),w));
   m.Brier=r4(Mean(Enumerable.Range(0,n).Select(i=>(p[i]-y[i])*(p[i]-y[i])).ToArray(),w));m.BrierReferencia=r4(Mean(Enumerable.Range(0,n).Select(i=>(q[i]-y[i])*(q[i]-y[i])).ToArray(),w));double auc=ModelMath.Auc(p,y,w);m.Auc=double.IsNaN(auc)?-1:r4(auc);double chance;m.Ece=r4(ModelMath.Ece(p,y,w,out chance));m.EceAcaso=r4(chance);
   var diff=Enumerable.Range(0,n).Select(i=>a[i]-b[i]).ToArray();m.Diferenca=r4(Mean(diff,w));double lo,hi;m.TemIntervalo=ModelMath.Between(diff,w,rows.Select(r=>r.At).ToArray(),out lo,out hi,out m.Blocos);if(m.TemIntervalo){m.DiferencaDe=r4(lo);m.DiferencaAte=r4(hi);}
   if(said==null){m.RespostasPct=m.ErroPct=m.SimPct=m.FalsosEntreAlertasPct=m.FalsosEntreSemEventoPct=m.RecuperacaoPct=m.ForaDoConhecidoPct=-1;return m;}
   double all=0,answered=0,wrong=0,yes=0,fake=0,none=0,events=0,far=0;for(int i=0;i<n;i++){all+=w[i];if(y[i]==1)events+=w[i];else none+=w[i];if(said[i].Why=="diferente do que o treino conheceu")far+=w[i];if(said[i].Says==ModelFile.Silent)continue;answered+=w[i];bool alarm=said[i].Says==ModelFile.Yes;if(alarm)yes+=w[i];if(alarm!=(y[i]==1))wrong+=w[i];if(alarm&&y[i]==0)fake+=w[i];}
   m.RespostasPct=Pct(answered,all);m.ErroPct=Pct(wrong,answered);m.SimPct=Pct(yes,all);m.FalsosEntreAlertasPct=Pct(fake,yes);m.FalsosEntreSemEventoPct=Pct(fake,none);m.RecuperacaoPct=Pct(yes-fake,events);m.ForaDoConhecidoPct=Pct(far,all);
   double middle=said.Select(v=>v.Distance).OrderBy(v=>v).ElementAt(n/2);Func<int,double> age=i=>rows[i].Value(Age);var cuts=new List<ModelSlice>();Action<string,Func<int,bool>> cut=(name,take)=>{var at=Enumerable.Range(0,n).Where(take).ToArray();if(at.Length==0)return;var part=at.Select(i=>rows[i]).ToArray();var v=ModelMath.Weights(part);double u=ModelMath.Auc(at.Select(i=>p[i]).ToArray(),at.Select(i=>y[i]).ToArray(),v);cuts.Add(new ModelSlice{Nome=name,Grupos=part.Select(r=>r.Group).Distinct().Count(),GruposComEvento=at.Where(i=>y[i]==1).Select(i=>rows[i].Group).Distinct().Count(),Perda=r4(Mean(at.Select(i=>a[i]).ToArray(),v)),PerdaReferencia=r4(Mean(at.Select(i=>b[i]).ToArray(),v)),Auc=double.IsNaN(u)?-1:r4(u)});};
   cut(NewPools,i=>age(i)<=60);cut("pools com mais de 60 min",i=>age(i)>60);cut(Unlike,i=>said[i].Distance>=middle);m.Recortes=cuts.ToArray();return m;
  }
  // There are only two states, and none of them authorises anything. Exploratory = an exercise. Candidate = worth the closed test and a longer observation, by the decision of a person.
  static void State(ModelFile o,ModelData d,int target){
   var why=new List<string>();foreach(var n in Needs(d,target).Where(n=>!n.Ok))why.Add(n.Name+": "+n.Have+", "+n.Want);var v=o.Validacao;
   if(o.Uso!=ModelData.Real)why.Add("ensaio com dados sintéticos, que nunca serve para o mercado real");if(o.Modelo.Simple)why.Add("nenhum modelo superou uma regra simples dentro do treino");
   if(!v.TemIntervalo)why.Add("só "+v.Blocos+" blocos de quatro horas na validação, e o intervalo exige 10");else if(!(v.DiferencaAte<0))why.Add("a vantagem sobre a regra simples não ficou demonstrada na validação");Func<double,string> points=e=>(100*e).ToString("0.0",CultureInfo.GetCultureInfo("pt-BR"));if(v.Ece-v.EceAcaso>.05)why.Add("as probabilidades erram "+points(v.Ece)+" pontos em média na validação. O acaso explica "+points(v.EceAcaso)+", e o limite é 5 além disso");
   foreach(var x in v.Recortes.Where(x=>(x.Nome==NewPools||x.Nome==Unlike)&&x.Grupos>=30&&!(x.Perda<x.PerdaReferencia)))why.Add("não supera a regra simples em "+x.Nome);
   if(!o.AteNao.HasValue&&!o.DesdeSim.HasValue)why.Add("o modelo se abstém sempre");o.Motivos=why.ToArray();o.Estado=why.Count==0?ModelFile.Candidate:ModelFile.Exploratory;
  }
  // The closed part, once. Whoever calls must register the opening: the second look at the same test is not a confirmation any more.
  public static ModelMeasure OpenTest(ModelFile o,ModelData d){
   if(d.Identity()!=o.Dados)throw new InvalidDataException("os dados não são os mesmos do treino");int k=Array.FindIndex(ModelTarget.All,t=>t.Key==o.Alvo);if(!d.Accept(o))throw new InvalidDataException("o modelo pede um atributo que esta versão não tem");return On(o,d.Of(LearnSet.Test,k),k);}
 }
}
