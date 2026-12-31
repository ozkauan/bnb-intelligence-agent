using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // ---- The mathematics of the offline training. Everything is deterministic: the same table gives the same model, number by number.

 // How one attribute enters. All of it is learned in the training, and never from the validation, from the test or from the Shadow.
 public sealed class ModelInput {
  public string Nome,Forma;public double Mediana,Menor,Maior,Media,Desvio=1,CoberturaPct,IdadeMediana,IdadeMaior;public bool Falta;
  public double[] Faixas=new double[0],Fracoes=new double[0]; // the tenths of the training and the share in each one. The last share is of the missing ones
  internal int From;
  public int Band(double raw){if(double.IsNaN(raw))return Faixas.Length+1;int b=0;while(b<Faixas.Length&&raw>Faixas[b])b++;return b;}
 }
 public sealed class ModelEncoder {
  public ModelInput[] Inputs;public const double LeastCoverage=.05;
  public int Width{get{return Inputs.Length+Inputs.Count(i=>i.Falta);}}
  static double At(double[] sorted,double q){return sorted[(int)Math.Min(sorted.Length-1,Math.Max(0,Math.Floor(q*(sorted.Length-1)+.5)))];}
  public static ModelEncoder Fit(ModelRow[] rows,List<ModelAttribute> all){
   var list=new List<ModelInput>();for(int k=0;k<all.Count;k++){
    var a=all[k];if(!a.Used)continue;var raw=new List<double>();var ages=new List<double>();foreach(var r in rows){double v=r.Value(k);if(!double.IsNaN(v)){raw.Add(v);ages.Add(r.Age(k));}}
    if(raw.Count<rows.Length*LeastCoverage||raw.Count<10)continue;raw.Sort();ages.Sort();var sorted=raw.ToArray();var x=new ModelInput{Nome=a.Name,Forma=a.Shape,CoberturaPct=Math.Round(100.0*raw.Count/rows.Length,1),IdadeMediana=Math.Round(At(ages.ToArray(),.5),1),IdadeMaior=Math.Round(ages[ages.Count-1],1),From=k};
    x.Menor=ModelAttributes.Bend(a.Shape,At(sorted,.01));x.Maior=ModelAttributes.Bend(a.Shape,At(sorted,.99));x.Falta=raw.Count<rows.Length*.98&&raw.Count>rows.Length*.02;
    if(!(x.Maior>x.Menor)){x.Maior=x.Menor=ModelAttributes.Bend(a.Shape,sorted[0]);if(!x.Falta)continue;}
    x.Mediana=Clip(ModelAttributes.Bend(a.Shape,At(sorted,.5)),x);double sum=0,two=0;foreach(var v in sorted){double y=Clip(ModelAttributes.Bend(a.Shape,v),x);sum+=y;two+=y*y;}x.Media=sum/sorted.Length;x.Desvio=Math.Sqrt(Math.Max(0,two/sorted.Length-x.Media*x.Media));if(!(x.Desvio>1e-9))x.Desvio=1;
    x.Faixas=Enumerable.Range(1,9).Select(d=>At(sorted,d/10.0)).Distinct().ToArray();var share=new double[x.Faixas.Length+2];foreach(var v in sorted)share[x.Band(v)]++;share[share.Length-1]=rows.Length-sorted.Length;x.Fracoes=share.Select(s=>Math.Round(s/rows.Length,6)).ToArray();list.Add(x);
   }return new ModelEncoder{Inputs=list.ToArray()};
  }
  static double Clip(double v,ModelInput x){return Math.Min(x.Maior,Math.Max(x.Menor,v));}
  // An attribute that is missing gets the middle of the training and, in a column of its own, the fact that it is missing.
  public double[] Encode(ModelRow r){
   var to=new double[Width];int more=Inputs.Length;for(int i=0;i<Inputs.Length;i++){var x=Inputs[i];double v=r.Value(x.From);bool gone=double.IsNaN(v);to[i]=((gone?x.Mediana:Clip(ModelAttributes.Bend(x.Forma,v),x))-x.Media)/x.Desvio;if(x.Falta)to[more++]=gone?1:0;}return to;
  }
  // The place of each attribute in a table, by name. False when the table does not know one of them.
  public bool Bind(List<ModelAttribute> all){var at=new Dictionary<string,int>(StringComparer.Ordinal);for(int i=0;i<all.Count;i++)at[all[i].Name]=i;foreach(var x in Inputs){int i;x.From=at.TryGetValue(x.Nome,out i)?i:int.MaxValue;}return Inputs.All(x=>x.From!=int.MaxValue);}
  public string Column(int k){if(k<Inputs.Length)return Inputs[k].Nome;return "falta de "+Inputs.Where(i=>i.Falta).ElementAt(k-Inputs.Length).Nome;}
  // Distance of Gower between a sample and a prototype: the usual range of an attribute goes from 0 to 1, and an attribute that only one of them has counts 1.
  // What is beyond that range stays beyond it, by up to four times: cut at the limit, a value never seen would look like the largest one seen.
  public const float Lacks=-9f;
  public float[] Shape(ModelRow r){return Inputs.Select(x=>{double v=r.Value(x.From);if(double.IsNaN(v))return Lacks;v=ModelAttributes.Bend(x.Forma,v);return x.Maior>x.Menor?(float)Math.Max(-4,Math.Min(5,(v-x.Menor)/(x.Maior-x.Menor))):v==x.Menor?0f:1f;}).ToArray();}
  public static double Gower(float[] a,float[] b){double d=0;int n=0;for(int i=0;i<a.Length;i++){bool x=a[i]==Lacks,y=b[i]==Lacks;if(x&&y)continue;n++;d+=x||y?1:Math.Abs(a[i]-b[i]);}return n==0?1:d/n;}
  // How many attributes are beyond what 98% of the training had, by more than half of that width.
  public int Beyond(ModelRow r){return Inputs.Count(x=>{double v=r.Value(x.From);if(double.IsNaN(v))return false;double y=ModelAttributes.Bend(x.Forma,v),far=Math.Max(1e-9,(x.Maior-x.Menor)/2);return y<x.Menor-far||y>x.Maior+far;});}
 }

 public sealed class ModelTree {public int A=-1,B=-1,C=-1;public double Ca,Cb,Cc;public double[] Folhas=new double[4]; // A divides, B and C divide each side. -1 = that side does not divide
  public double Of(double[] x){if(A<0)return Folhas[0];bool right=x[A]>Ca;int k=right?C:B;double cut=right?Cc:Cb;return Folhas[(right?2:0)+(k>=0&&x[k]>cut?1:0)];}
 }
 // The score of a sample, before the calibration. Five families, from the simplest to the least simple.
 public sealed class ModelCore {
  public const string Constant="média do treino",Agent="decisão do agente",Rule="um só corte",Linear="regressão logística",Trees="árvores pequenas";
  public string Familia;public double Config;public double Base,Sim,Nao;public int Coluna=-1;public double Corte;public double[] Pesos;public ModelTree[] Arvores;
  [System.Web.Script.Serialization.ScriptIgnore]public bool Simple{get{return Familia==Constant||Familia==Agent||Familia==Rule;}}
  [System.Web.Script.Serialization.ScriptIgnore]public string Name{get{return Familia==Linear?Familia+" (penalidade "+Config.ToString(CultureInfo.InvariantCulture)+")":Familia==Trees?Familia+" ("+Config.ToString(CultureInfo.InvariantCulture)+")":Familia;}}
  public double Score(double[] x,bool approved){
   if(Familia==Constant)return Base;if(Familia==Agent)return approved?Sim:Nao;if(Familia==Rule)return Coluna<0?Base:x[Coluna]>Corte?Sim:Nao;double s=Base;
   if(Familia==Linear)for(int i=0;i<Pesos.Length;i++)s+=Pesos[i]*x[i];else foreach(var t in Arvores)s+=t.Of(x);return s;
  }
 }

 public static class ModelMath {
  public static double Sigmoid(double s){return s>35?1-1e-15:s<-35?1e-15:1/(1+Math.Exp(-s));}
  public static double Logit(double p){p=Math.Min(1-1e-9,Math.Max(1e-9,p));return Math.Log(p/(1-p));}
  public static double Loss(double p,int y){return -Math.Log(Math.Max(1e-12,y==1?p:1-p));}
  // One group, one vote: the samples of a group share it.
  public static double[] Weights(ModelRow[] rows){var n=rows.GroupBy(r=>r.Group).ToDictionary(g=>g.Key,g=>g.Count());return rows.Select(r=>1.0/n[r.Group]).ToArray();}

  // ---- Training of each family. y is 0 or 1, w is the weight.
  static double Rate(double yes,double all){return Logit((yes+1)/(all+2));} // with one imaginary case of each kind, so a side without events is never certain
  public static ModelCore Fit(string family,double config,double[][] x,int[] y,double[] w,bool[] approved){
   double all=w.Sum(),yes=0;for(int i=0;i<y.Length;i++)yes+=w[i]*y[i];var m=new ModelCore{Familia=family,Config=config,Base=Rate(yes,all)};
   if(family==ModelCore.Agent){double a=0,ay=0;for(int i=0;i<y.Length;i++)if(approved[i]){a+=w[i];ay+=w[i]*y[i];}m.Sim=Rate(ay,a);m.Nao=Rate(yes-ay,all-a);if(a<10||all-a<10)m.Sim=m.Nao=m.Base;}
   else if(family==ModelCore.Rule)OneCut(m,x,y,w,all,yes);else if(family==ModelCore.Linear)Newton(m,x,y,w,config);else if(family==ModelCore.Trees)Boost(m,x,y,w,(int)config);return m;
  }
  // The best single question "is this attribute above this value". This is the rule that a person could write by hand, and that a model needs to beat.
  static void OneCut(ModelCore m,double[][] x,int[] y,double[] w,double all,double yes){
   Func<double,double,double> cost=(n,e)=>{if(n<=0)return 0;double p=Sigmoid(Rate(e,n));return -(e*Math.Log(p)+(n-e)*Math.Log(1-p));};double best=cost(all,yes),least=Math.Max(10,all*.05);int width=x.Length==0?0:x[0].Length;
   for(int k=0;k<width;k++){
    var order=Enumerable.Range(0,x.Length).ToArray();var keys=x.Select(r=>r[k]).ToArray();Array.Sort(keys,order);double n=0,e=0;
    for(int i=0;i<order.Length-1;i++){n+=w[order[i]];e+=w[order[i]]*y[order[i]];if(keys[i]==keys[i+1]||n<least||all-n<least)continue;double c=cost(n,e)+cost(all-n,yes-e);if(c<best-1e-9){best=c;m.Coluna=k;m.Corte=(keys[i]+keys[i+1])/2;m.Nao=Rate(e,n);m.Sim=Rate(yes-e,all-n);}}
   }
  }
  static void Newton(ModelCore m,double[][] x,int[] y,double[] w,double penalty){
   int p=x.Length==0?0:x[0].Length,n=x.Length;var b=new double[p+1];b[p]=m.Base;
   for(int turn=0;turn<12;turn++){
    var h=new double[p+1,p+1];var g=new double[p+1];
    for(int i=0;i<n;i++){var r=x[i];double s=b[p];for(int j=0;j<p;j++)s+=b[j]*r[j];double q=Sigmoid(s),d=w[i]*(q-y[i]),v=w[i]*Math.Max(1e-6,q*(1-q));for(int j=0;j<p;j++){double a=r[j];if(a==0)continue;g[j]+=d*a;double va=v*a;for(int k=0;k<=j;k++)h[j,k]+=va*r[k];h[p,j]+=va;}g[p]+=d;h[p,p]+=v;}
    for(int j=0;j<p;j++){g[j]+=penalty*b[j];h[j,j]+=penalty;}h[p,p]+=1e-6;var step=Solve(h,g);double size=0;for(int j=0;j<=p;j++){double t=Math.Max(-3,Math.Min(3,step[j]));b[j]-=t;size=Math.Max(size,Math.Abs(t));}if(size<1e-6)break;
   }m.Pesos=b.Take(p).ToArray();m.Base=b[p];
  }
  // Cholesky. h has only its lower half.
  static double[] Solve(double[,] h,double[] g){
   int n=g.Length;for(int j=0;j<n;j++){double d=h[j,j];for(int k=0;k<j;k++)d-=h[j,k]*h[j,k];d=Math.Sqrt(Math.Max(1e-9,d));h[j,j]=d;for(int i=j+1;i<n;i++){double s=h[i,j];for(int k=0;k<j;k++)s-=h[i,k]*h[j,k];h[i,j]=s/d;}}
   var z=new double[n];for(int i=0;i<n;i++){double s=g[i];for(int k=0;k<i;k++)s-=h[i,k]*z[k];z[i]=s/h[i,i];}for(int i=n-1;i>=0;i--){double s=z[i];for(int k=i+1;k<n;k++)s-=h[k,i]*z[k];z[i]=s/h[i,i];}return z;
  }
  // Small trees, one after the other, each one correcting a tenth of what is still wrong. A leaf needs ten groups.
  static void Boost(ModelCore m,double[][] x,int[] y,double[] w,int rounds){
   const double pace=.1,least=10,soft=5;int n=x.Length,p=n==0?0:x[0].Length;var cuts=new double[p][];var bin=new byte[p][];
   for(int k=0;k<p;k++){var sorted=x.Select(r=>r[k]).OrderBy(v=>v).ToArray();cuts[k]=Enumerable.Range(1,15).Select(q=>sorted[(int)((long)q*n/16)]).Distinct().ToArray();bin[k]=new byte[n];for(int i=0;i<n;i++){int b=0;while(b<cuts[k].Length&&x[i][k]>cuts[k][b])b++;bin[k][i]=(byte)b;}}
   var s=Enumerable.Repeat(m.Base,n).ToArray();var g=new double[n];var h=new double[n];var trees=new List<ModelTree>();var side=new int[n]; // 0 = root, 1 and 2 = its sides
   for(int t=0;t<rounds;t++){
    for(int i=0;i<n;i++){double q=Sigmoid(s[i]);g[i]=w[i]*(q-y[i]);h[i]=w[i]*Math.Max(1e-6,q*(1-q));side[i]=0;}
    var tree=new ModelTree();int col;double cut;if(!Best(0,side,bin,cuts,g,h,w,least,soft,out col,out cut))break;tree.A=col;tree.Ca=cut;for(int i=0;i<n;i++)side[i]=x[i][col]>cut?2:1;
    if(Best(1,side,bin,cuts,g,h,w,least,soft,out col,out cut)){tree.B=col;tree.Cb=cut;}if(Best(2,side,bin,cuts,g,h,w,least,soft,out col,out cut)){tree.C=col;tree.Cc=cut;}
    var lg=new double[4];var lh=new double[4];for(int i=0;i<n;i++){int f=Leaf(tree,x[i]);lg[f]+=g[i];lh[f]+=h[i];}for(int f=0;f<4;f++)tree.Folhas[f]=-pace*lg[f]/(lh[f]+soft);for(int i=0;i<n;i++)s[i]+=tree.Folhas[Leaf(tree,x[i])];trees.Add(tree);
   }m.Arvores=trees.ToArray();
  }
  static int Leaf(ModelTree t,double[] x){bool right=x[t.A]>t.Ca;int k=right?t.C:t.B;return (right?2:0)+(k>=0&&x[k]>(right?t.Cc:t.Cb)?1:0);}
  static bool Best(int node,int[] side,byte[][] bin,double[][] cuts,double[] g,double[] h,double[] w,double least,double soft,out int col,out double cut){
   col=-1;cut=0;double best=1e-6;int n=side.Length;for(int k=0;k<bin.Length;k++){
    if(cuts[k].Length==0)continue;var sg=new double[17];var sh=new double[17];var sw=new double[17];var b=bin[k];for(int i=0;i<n;i++)if(side[i]==node){sg[b[i]]+=g[i];sh[b[i]]+=h[i];sw[b[i]]+=w[i];}
    double G=sg.Sum(),H=sh.Sum(),W=sw.Sum(),a=0,c=0,d=0,whole=G*G/(H+soft);for(int j=0;j<cuts[k].Length;j++){a+=sg[j];c+=sh[j];d+=sw[j];if(d<least||W-d<least)continue;double gain=a*a/(c+soft)+(G-a)*(G-a)/(H-c+soft)-whole;if(gain>best){best=gain;col=k;cut=cuts[k][j];}}
   }return col>=0;
  }

  // ---- Calibration of Platt: two numbers that turn the score into a probability, learned from predictions of samples that the model had not seen.
  public static void Platt(double[] s,int[] y,double[] w,out double a,out double b){
   a=1;b=0;double yes=0,all=w.Sum();for(int i=0;i<y.Length;i++)yes+=w[i]*y[i];if(yes<10||all-yes<10)return;double hi=(yes+1)/(yes+2),lo=1/(all-yes+2);
   for(int turn=0;turn<50;turn++){double ga=1e-3*(a-1),gb=0,haa=1e-3,hab=0,hbb=1e-9;for(int i=0;i<s.Length;i++){double q=Sigmoid(a*s[i]+b),d=w[i]*(q-(y[i]==1?hi:lo)),v=w[i]*Math.Max(1e-9,q*(1-q));ga+=d*s[i];gb+=d;haa+=v*s[i]*s[i];hab+=v*s[i];hbb+=v;}
    double det=haa*hbb-hab*hab;if(Math.Abs(det)<1e-12)break;double da=(hbb*ga-hab*gb)/det,db=(haa*gb-hab*ga)/det;da=Math.Max(-1,Math.Min(1,da));db=Math.Max(-1,Math.Min(1,db));a-=da;b-=db;if(Math.Abs(da)+Math.Abs(db)<1e-9)break;}
   if(!(a>0)){a=0;b=Logit(yes/all);} // a score that points to the wrong side is worth nothing: the answer becomes the average
  }

  // ---- Measures
  public static double Auc(double[] p,int[] y,double[] w){var o=Enumerable.Range(0,p.Length).OrderBy(i=>p[i]).ToArray();double pos=0,neg=0,sum=0;for(int i=0;i<o.Length;){int j=i;double a=0,b=0;while(j<o.Length&&p[o[j]]==p[o[i]]){if(y[o[j]]==1)a+=w[o[j]];else b+=w[o[j]];j++;}sum+=a*(neg+b/2);pos+=a;neg+=b;i=j;}return pos>0&&neg>0?sum/(pos*neg):double.NaN;}
  // Distance between what was said and what happened, in ten slices with the same number of samples.
  public static double Ece(double[] p,int[] y,double[] w){double chance;return Ece(p,y,w,out chance);}
  // chance = what this same measure gives, on average, when every probability is right. With few samples it is far from zero, and calling it an error of the model would refuse good ones.
  public static double Ece(double[] p,int[] y,double[] w,out double chance){
   chance=0;var o=Enumerable.Range(0,p.Length).OrderBy(i=>p[i]).ToArray();double all=w.Sum(),sum=0;int k=Math.Min(10,Math.Max(1,p.Length/20));
   for(int b=0;b<k;b++){double a=0,e=0,var=0;for(int i=(int)((long)b*o.Length/k);i<(int)((long)(b+1)*o.Length/k);i++){int x=o[i];a+=w[x]*p[x];e+=w[x]*y[x];var+=w[x]*w[x]*p[x]*(1-p[x]);}sum+=Math.Abs(a-e);chance+=Math.Sqrt(2*var/Math.PI);}
   if(!(all>0)){chance=double.NaN;return double.NaN;}chance/=all;return sum/all;
  }
  static double LogGamma(double z){double[] c={76.18009172947146,-86.50532032941677,24.01409824083091,-1.231739572450155,.1208650973866179e-2,-.5395239384953e-5};double x=z,t=x+5.5;t-=(x+.5)*Math.Log(t);double s=1.000000000190015;foreach(var v in c)s+=v/++z;return -t+Math.Log(2.5066282746310005*s/x);}
  // The highest rate that is still compatible with k errors in n, with one side of 90% (Clopper and Pearson).
  public static double Upper(double errors,double cases,double doubt=.1){
   int n=(int)Math.Floor(cases+1e-9),k=(int)Math.Ceiling(errors-1e-9);if(n<=0||k>=n)return 1;double lo=0,hi=1;for(int t=0;t<50;t++){double p=(lo+hi)/2,sum=0;for(int i=0;i<=k;i++)sum+=Math.Exp(LogGamma(n+1)-LogGamma(i+1)-LogGamma(n-i+1)+(i==0?0:i*Math.Log(p))+(n-i)*Math.Log(1-p));if(sum>doubt)lo=p;else hi=p;}return hi;
  }
  // Difference between two losses, drawn again by blocks of four hours: samples of the same hours share the same market, and drawing them one by one would promise too much.
  public static bool Between(double[] diff,double[] w,DateTime[] at,out double low,out double high,out int blocks){
   var all=Enumerable.Range(0,diff.Length).GroupBy(i=>at[i].Ticks/TimeSpan.TicksPerHour/4).OrderBy(g=>g.Key).Select(g=>new[]{g.Sum(i=>w[i]*diff[i]),g.Sum(i=>w[i])}).ToArray();blocks=all.Length;low=high=double.NaN;if(blocks<10)return false;
   uint seed=2463534242;var got=new double[1000];for(int t=0;t<got.Length;t++){double a=0,b=0;for(int i=0;i<all.Length;i++){seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;var x=all[seed%(uint)all.Length];a+=x[0];b+=x[1];}got[t]=b>0?a/b:0;}Array.Sort(got);low=got[24];high=got[974];return true;
  }
  // Population stability index between the training and what arrives now.
  public static double Drift(double[] before,double[] now){double s=0;for(int i=0;i<before.Length;i++){double a=Math.Max(.0005,before[i]),b=Math.Max(.0005,now[i]);s+=(b-a)*Math.Log(b/a);}return s;}
 }
}
