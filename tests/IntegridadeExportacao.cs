using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // Cuts of time that coincide, and folders of export whose manifest cannot be believed. Every contract, time and price here is invented.
 public partial class MainForm {
  static void ExportTests(Dictionary<string,Action> to){
   to["aprendizado cortes coincidentes"]=LearnTiesTest;to["aprendizado cortes reabertos"]=LearnReopenTest;to["aprendizado cortes validos"]=LearnSameCutsTest;to["aprendizado manifesto"]=LearnManifestTest;to["aprendizado manifesto ausente"]=LearnFolderTest;to["aprendizado exportacao interrompida"]=LearnStoppedTest;
  }
  // hours = the hour of each sample, in the order of the records.
  static List<HistoryEvent> LearnAt(IEnumerable<double> hours,Func<int,string> creator=null){int n=0;var all=new List<HistoryEvent>();foreach(double h in hours){all.AddRange(LearnPair(n,L0.AddHours(h),LCa(1000+n),creator==null?null:creator(n)));n++;}return all;}
  static double[] Hours(params int[] pairs){var all=new List<double>();for(int i=0;i<pairs.Length;i+=2)all.AddRange(Enumerable.Repeat((double)pairs[i],pairs[i+1]));return all.ToArray();}
  static HistoryStore LearnDisk(IEnumerable<HistoryEvent> all){var s=new HistoryStore(Path.Combine(NewFolder(),"d"),2);foreach(var e in all)s.Add(e);s.Flush();return s;}
  static string LearnTry(HistoryStore s,string to,out LearnSet set,bool freeze=false){set=null;try{return LearnSet.Export(s,to,out set,freeze);}catch(IOException e){return "recusada: "+e.Message;}}
  // What must be true of every division, whatever the times are.
  static void Sound(LearnSet d,string what){
   var reach=TimeSpan.FromMinutes(LearnTrack.EndMinutes);if(d.NoDivision!=null){Check(!d.Cut1.HasValue&&!d.Cut2.HasValue&&d.Rows.All(r=>r.Part==LearnSet.Out&&r.Weight==0),"sem divisao, nada tem parte nem peso, "+what);return;}
   Check(d.Cut1<d.Cut2&&d.Rows.Any(r=>r.At==d.Cut1)&&d.Rows.Any(r=>r.At==d.Cut2),"o primeiro corte vem antes do segundo, e os dois sao horas de amostras, "+what+": "+d.Cut1+" "+d.Cut2);
   Check(d.Rows.All(r=>r.Part==LearnSet.Out||(r.Part==LearnSet.Train?r.At+reach<d.Cut1:r.Part==LearnSet.Validation?r.At>=d.Cut1&&r.At+reach<d.Cut2:r.At>=d.Cut2)),"cada parte no seu tempo, com os 125 minutos do resultado, "+what);
   Check(d.Rows.GroupBy(r=>r.At).All(g=>g.Select(r=>r.At<d.Cut1?0:r.At<d.Cut2?1:2).Distinct().Count()==1),"amostras do mesmo instante ficam no mesmo periodo, "+what);
   Check(d.Rows.Where(r=>r.Part!=LearnSet.Out).GroupBy(r=>r.Group).All(g=>g.Select(r=>r.Part).Distinct().Count()==1&&Math.Abs(g.Sum(r=>r.Weight)-1)<1e-9)&&d.Rows.Where(r=>r.Part==LearnSet.Out).All(r=>r.Weight==0),"grupos em uma parte so, com peso um, "+what);
  }
  static int Of(LearnSet d,string part){return d.Rows.Count(r=>r.Part==part);}

  static void LearnTiesTest(){
   // The defect: 60% and 80% fall on the same instant, the export froze equal cuts, and the next one refused the folder.
   var cases=new Dictionary<string,double[]>{{"bloco grande no meio",Hours(0,5,10,12,20,3)},{"bloco grande no fim",Hours(0,4,10,4,20,12)},{"tres horarios",Hours(0,2,5,2,10,6)},{"bloco grande no comeco",Hours(0,17,10,2,20,1)},{"dois blocos",Hours(0,10,30,10,31,1,40,1)}};
   foreach(var c in cases){var d=LearnSet.Of(LearnAt(c.Value));Sound(d,c.Key);Check(d.NoDivision==null&&Of(d,LearnSet.Train)>0&&Of(d,LearnSet.Validation)>0&&Of(d,LearnSet.Test)>0,"com horarios bastantes, as tres partes existem, "+c.Key+": "+Of(d,LearnSet.Train)+" "+Of(d,LearnSet.Validation)+" "+Of(d,LearnSet.Test));}
   Check(LearnSet.Of(LearnAt(cases["bloco grande no meio"])).Cut1==L0.AddHours(10)&&LearnSet.Of(LearnAt(cases["bloco grande no meio"])).Cut2==L0.AddHours(20),"o bloco inteiro fica na validacao");
   // Without enough times there is no division, and the reason is written.
   foreach(var c in new Dictionary<string,double[]>{{"tudo no mesmo instante",Hours(0,20)},{"dois instantes",Hours(0,10,10,10)},{"tudo em duas horas",Enumerable.Range(0,30).Select(i=>i*.07).ToArray()},{"dois grupos de horas",Hours(0,8,1,8,10,8,11,8)}}){
    var d=LearnSet.Of(LearnAt(c.Value));Sound(d,c.Key);Check(d.NoDivision!=null&&d.NoDivision.Contains("horários"),"falta diversidade de horarios, "+c.Key+": "+d.NoDivision);string text=LearnReport.Text(d);Check(text.Contains("Ainda não é possível: faltam horários")&&text.Contains("Nenhum retorno é mostrado"),"o relatorio explica, "+c.Key);
    var s=LearnDisk(LearnAt(c.Value));string to=Path.Combine(NewFolder(),"x");LearnSet set;string said=LearnTry(s,to,out set,true);Check(said.Contains("não foram congelados: faltam horários")&&!File.Exists(Path.Combine(to,"cortes.json")),"e nada e congelado, "+c.Key+": "+said);Check(LearnTry(s,to,out set).StartsWith("0 "),"a pasta continua boa, "+c.Key);}
   // The limit of 125 minutes: exactly there the result of the one before still touches the cut.
   Func<double,LearnSet> three=min=>LearnSet.Of(LearnAt(Hours(0,4).Concat(Enumerable.Repeat(min/60,4)).Concat(Enumerable.Repeat(2*min/60,4))));Check(three(125).NoDivision!=null&&three(124).NoDivision!=null,"125 minutos ainda nao bastam");var over=three(126);Sound(over,"126 minutos");Check(over.NoDivision==null&&Of(over,LearnSet.Validation)==4,"126 bastam");
   // Any times: the rules above hold, and a division exists whenever some pair of times allows one.
   var random=new Random(527);for(int round=0;round<150;round++){
    int n=random.Next(3,40),kinds=random.Next(1,9);var times=Enumerable.Range(0,kinds).Select(i=>random.Next(0,24)*.75).ToArray();var picked=Enumerable.Range(0,n).Select(i=>times[random.Next(kinds)]).OrderBy(x=>x).ToArray();var d=LearnSet.Of(LearnAt(picked,i=>random.Next(4)==0?"0x"+new string((char)('1'+random.Next(5)),40):null));string what="sorteio "+round;Sound(d,what);
    double gap=LearnTrack.EndMinutes/60.0;var t=picked.Distinct().ToArray();bool can=n>=5&&t.Any(x=>x>t[0]+gap+1e-9&&t.Any(y=>y>x+gap+1e-9));if(d.Groups>=3||d.NoDivision!=null&&d.NoDivision.Contains("horários"))Check((d.NoDivision==null)==can,"divide quando ha como, "+what+": "+d.NoDivision);}
  }

  // Everything that the program freezes, it opens again: at once, after the program closes and when the base grows.
  static void LearnReopenTest(){
   var random=new Random(5270);int frozen=0;for(int round=0;round<14;round++){
    double[] hours=round==0?Hours(0,5,10,12,20,3):round==1?Hours(0,2,5,2,10,6):Enumerable.Range(0,random.Next(8,30)).Select(i=>random.Next(0,9)*random.Next(1,3)*1.0).OrderBy(x=>x).ToArray();string what="rodada "+round;
    var all=LearnAt(hours,i=>i%6==1?"0x"+new string('8',40):null);string dir=Path.Combine(NewFolder(),"d"),to=Path.Combine(NewFolder(),"x");var s=new HistoryStore(dir,2);foreach(var e in all)s.Add(e);s.Flush();LearnSet set;string said=LearnTry(s,to,out set,true);bool has=File.Exists(Path.Combine(to,"cortes.json"));Check(said.Contains("congelados nesta")==has&&!said.StartsWith("recusada"),"congela ou explica, "+what+": "+said);
    if(!has){Check(said.Contains("não foram congelados"),what);continue;}frozen++;Sound(set,what);string first=Parts(set,LearnSet.Train,LearnSet.Validation),cuts=File.ReadAllText(Path.Combine(to,"cortes.json"));Check(new[]{LearnSet.Train,LearnSet.Validation,LearnSet.Test}.All(p=>Of(set,p)>0),"nenhuma parte vazia, "+what);
    Check(LearnTry(s,to,out set).Contains("mantidos")&&Parts(set,LearnSet.Train,LearnSet.Validation)==first,"a exportacao seguinte aceita, "+what);
    // Another program reads the same files, and new samples arrive, many of them in one instant.
    var again=new HistoryStore(dir,2);for(int step=1;step<=2;step++){for(int i=0;i<6;i++)foreach(var e in LearnPair(500*step+i,L0.AddHours(hours.Last()+20*step),LCa(5000*step+i),i==0?"0x"+new string('8',40):null))again.Add(e);again.Flush();
     said=LearnTry(again,to,out set);Check(said.Contains("mantidos")&&Parts(set,LearnSet.Train,LearnSet.Validation)==first&&File.ReadAllText(Path.Combine(to,"cortes.json"))==cuts,"depois de reiniciar e crescer, treino e validacao iguais, "+what+": "+said);Sound(set,what);}
    string full=Path.Combine(NewFolder(),"y");Directory.CreateDirectory(full);File.WriteAllText(Path.Combine(full,"cortes.json"),cuts);LearnTry(again,full,out set);foreach(var f in new[]{"amostras.csv","resultados.csv","divisao.csv"})Check(File.ReadAllText(Path.Combine(full,f))==File.ReadAllText(Path.Combine(to,f)),"por partes ou de uma vez, o mesmo arquivo, "+what+": "+f);
   }Check(frozen>=8,"rodadas congeladas: "+frozen);
   // A part that would only repeat groups of the earlier ones is not a study.
   string who="0x"+new string('9',40);var same=LearnDisk(LearnAt(Hours(0,6,10,2,20,2),i=>i==0||i>=6&&i<8?who:null));string empty=Path.Combine(NewFolder(),"x");LearnSet one;string why=LearnTry(same,empty,out one,true);Check(why.Contains("não foram congelados")&&why.Contains("validação")&&!File.Exists(Path.Combine(empty,"cortes.json")),"validacao so com grupos do treino nao e congelada: "+why);
  }

  // Where the old rule already gave good cuts, nothing changes.
  static void LearnSameCutsTest(){
   foreach(int n in new[]{20,41,100}){var all=LearnAt(Enumerable.Range(0,n).Select(i=>(double)i));var d=LearnSet.Of(all);var at=d.Rows.Select(r=>r.At).ToArray();Check(d.Cut1==at[n*6/10]&&d.Cut2==at[n*8/10],"os cortes continuam em 60% e 80%, "+n);Sound(d,n+" amostras");}
   var pairs=LearnAt(Enumerable.Range(0,100).Select(i=>(double)(i/2)));var two=LearnSet.Of(pairs);Check(two.Cut1==L0.AddHours(30)&&two.Cut2==L0.AddHours(40),"horas repetidas sem problema tambem");
   var old=LearnSet.Of(pairs,L0.AddHours(12),L0.AddHours(13));Check(old.NoDivision==null&&old.Cut1==L0.AddHours(12)&&old.Cut2==L0.AddHours(13)&&Of(old,LearnSet.Validation)==0,"cortes ja congelados valem como estao, mesmo que hoje nao fossem escolhidos");
  }

  // ---- The manifest
  static string LearnPhoto(string to){return string.Join("\n",Directory.GetFiles(to).OrderBy(f=>f,StringComparer.Ordinal).Select(f=>Path.GetFileName(f)+" "+History.Hash(Convert.ToBase64String(File.ReadAllBytes(f)))+" "+File.GetLastWriteTimeUtc(f).Ticks));}
  static bool LearnSame(string a,string b,params string[] but){return Directory.GetFiles(b).Select(Path.GetFileName).Where(f=>!but.Contains(f)).All(f=>File.ReadAllBytes(Path.Combine(a,f)).SequenceEqual(File.ReadAllBytes(Path.Combine(b,f))));}
  // The same content as another program would write it: spaces, lines, another order.
  static string Pretty(string json,bool reverse){var js=new JavaScriptSerializer();var d=(Dictionary<string,object>)js.DeserializeObject(json);var keys=reverse?d.Keys.Reverse():d.Keys;return "{\r\n"+string.Join(" ,\r\n",keys.Select(k=>"\t\""+k+"\"  :  "+js.Serialize(d[k])))+"\r\n}\r\n";}
  static void LearnManifestTest(){
   var all=LearnAt(Enumerable.Range(0,40).Select(i=>(double)i));var s=LearnDisk(all);string root=NewFolder(),model=Path.Combine(root,"m"),loose=Path.Combine(root,"l");LearnSet set;LearnSet.Export(s,model,out set,true);LearnSet.Export(s,loose,out set);string first=File.ReadAllText(Path.Combine(model,"divisao.csv")),book=File.ReadAllText(Path.Combine(model,"manifesto.json")),cuts=File.ReadAllText(Path.Combine(model,"cortes.json")),free=File.ReadAllText(Path.Combine(loose,"manifesto.json"));var js=new JavaScriptSerializer();int n=0;
   foreach(var e in LearnPair(900,L0.AddHours(60),LCa(9900)))s.Add(e);s.Flush();
   Func<string,Action<Dictionary<string,object>>,string> edit=(json,change)=>{var d=js.Deserialize<Dictionary<string,object>>(json);change(d);return js.Serialize(d);};
   Func<string,string,string,string> folder=(from,manifest,frozen)=>{string to=Path.Combine(root,"t"+n++);CopyFolder(from,to);Action<string,string> put=(f,t)=>{if(t==null)File.Delete(Path.Combine(to,f));else File.WriteAllText(Path.Combine(to,f),t);};put("manifesto.json",manifest);if(from==model||frozen!=null)put("cortes.json",frozen);return to;};
   Action<string,string,string> refuses=(what,to,reason)=>{string before=LearnPhoto(to);LearnSet x;foreach(bool freeze in new[]{false,true}){string said=LearnTry(s,to,out x,freeze);Check(said.StartsWith("recusada")&&said.Contains("Nada foi escrito")&&said.Contains(reason),what+": "+said);Check(LearnPhoto(to)==before,what+": nenhum arquivo mudou");}};
   Action<string,string> keeps=(what,to)=>{LearnSet x;string said=LearnTry(s,to,out x);Check(said.Contains("mantidos")&&x.CutsFrozen&&File.ReadAllText(Path.Combine(to,"divisao.csv")).StartsWith(first),what+": "+said);Check(LearnTry(s,to,out x).Contains("continua valendo"),what+": e a seguinte tambem");};
   // The defect: with the file of the cuts lost, only one exact text of the manifest stopped a new division.
   refuses("cortes apagados",folder(model,book,null),"sumiu");refuses("cortes apagados, manifesto com espacos e linhas",folder(model,Pretty(book,false),null),"sumiu");refuses("cortes apagados, outra ordem",folder(model,Pretty(book,true),null),"sumiu");
   refuses("cortes apagados, espaco so no campo",folder(model,book.Replace("\"CortesCongelados\":true","\"CortesCongelados\" : true"),null),"sumiu");refuses("cortes apagados, nome com escape",folder(model,book.Replace("\"CortesCongelados\"","\"\\u0043ortesCongelados\""),null),"sumiu");
   // The same formats with everything in place.
   keeps("manifesto com espacos e linhas",folder(model,Pretty(book,false),cuts));keeps("outra ordem",folder(model,Pretty(book,true),Pretty(cuts,true)));
   var plain=folder(loose,Pretty(free,true),null);LearnSet y;Check(LearnTry(s,plain,out y).Contains("continua valendo")&&!y.CutsFrozen&&!File.Exists(Path.Combine(plain,"cortes.json")),"sem cortes congelados, outra formatacao continua a exportacao");
   // A manifest that cannot be believed, with the cuts lost: wherever it was cut, nothing is divided again.
   string torn=folder(model,book,null),tornCuts=folder(model,book,cuts);for(int size=0;size<book.Length;size++){File.WriteAllText(Path.Combine(torn,"manifesto.json"),book.Substring(0,size));LearnSet x;string said=LearnTry(s,torn,out x);if(!said.StartsWith("recusada")||!said.Contains("Nada foi escrito")||File.ReadAllText(Path.Combine(torn,"divisao.csv"))!=first)Check(false,"cortes apagados e manifesto cortado em "+size+": "+said);}Check(LearnSame(torn,model,"manifesto.json","cortes.json"),"cortado em qualquer ponto, o manifesto nunca libera outra divisao, e nada mudou");
   for(int size=0;size<cuts.Length;size++){File.WriteAllText(Path.Combine(tornCuts,"cortes.json"),cuts.Substring(0,size));LearnSet x;string said=LearnTry(s,tornCuts,out x);if(!said.Contains("não podem ser lidos"))Check(false,"cortes cortados em "+size+": "+said);}Check(File.ReadAllText(Path.Combine(tornCuts,"manifesto.json"))==book&&LearnSame(tornCuts,model,"cortes.json","manifesto.json"),"nem os cortes escritos pela metade");
   var wrong=new Dictionary<string,string>{
    {"sem CortesCongelados",edit(book,d=>d.Remove("CortesCongelados"))},{"CortesCongelados como texto",edit(book,d=>d["CortesCongelados"]="true")},{"CortesCongelados como numero",edit(book,d=>d["CortesCongelados"]=1)},{"CortesCongelados nulo",edit(book,d=>d["CortesCongelados"]=null)},{"sem Seq",edit(book,d=>d.Remove("Seq"))},{"Seq como texto",edit(book,d=>d["Seq"]="80")},{"Seq negativo",edit(book,d=>d["Seq"]=-1)},{"Seq com fracao",edit(book,d=>d["Seq"]=1.5)},
    {"sem Primeiro",edit(book,d=>d.Remove("Primeiro"))},{"sem cortes no manifesto",edit(book,d=>{d["Corte1"]=null;d["Corte2"]=null;})},{"so um corte",edit(book,d=>d["Corte2"]=null)},{"cortes trocados",edit(book,d=>{var a=d["Corte1"];d["Corte1"]=d["Corte2"];d["Corte2"]=a;})},{"data ilegivel",edit(book,d=>d["Corte1"]="ontem")},{"sem Arquivos",edit(book,d=>d.Remove("Arquivos"))},{"Arquivos como lista",edit(book,d=>d["Arquivos"]=new[]{1})},{"tamanho como texto",edit(book,d=>((Dictionary<string,object>)d["Arquivos"])["amostras.csv"]="10")},
    {"repetido, falso depois",book.Substring(0,book.Length-1)+",\"CortesCongelados\":false}"},{"repetido, falso antes","{\"CortesCongelados\":false,"+book.Substring(1)},{"repetido com outra caixa","{\"cortescongelados\":false,"+book.Substring(1)},{"lista",'['+book+']'},{"dois objetos",book+free},{"nulo","null"},{"vazio",""},{"outro texto","nada aqui"},{"escape invalido",book.Replace("\"Seq\"","\"S\\qeq\"")},{"aspas a mais",book.Replace("\"Seq\":","\"Seq\"\":")},{"aspas simples",book.Replace('"','\'')}};
   foreach(var w in wrong)refuses("cortes apagados, "+w.Key,folder(model,w.Value,null),"");
   // The same manifests with the cuts whole: the cuts are enough, and the manifest is made again.
   foreach(var w in wrong)keeps("cortes inteiros, "+w.Key,folder(model,w.Value,cuts));keeps("cortes inteiros, sem manifesto",folder(model,null,cuts));
   // Cuts that are not of this folder, or that somebody changed.
   string moved=History.Text(set.Rows[21].At);Func<string,string> seal=json=>{var f=js.Deserialize<LearnSet.Frozen>(json);return edit(json,d=>d["Selo"]=f.Seal());};string forged=seal(edit(cuts,d=>d["Corte1"]=moved));
   refuses("data trocada, com o selo refeito",folder(model,book,forged),"manifesto guardou");refuses("data trocada, selo refeito, sem manifesto",folder(model,null,forged),"última divisão usou");refuses("e com o manifesto cortado",folder(model,"{",forged),"última divisão usou");refuses("segunda data trocada, sem manifesto",folder(model,null,seal(edit(cuts,d=>d["Corte2"]=History.Text(set.Rows[35].At)))),"última divisão usou");
   refuses("manifesto de outra base",folder(model,edit(book,d=>d["Primeiro"]="outro"),cuts),"outra exportação");refuses("manifesto de outra regra",folder(model,edit(book,d=>d["RegraDivisao"]="D9"),cuts),"outra exportação");refuses("manifesto anterior ao congelamento",folder(model,edit(book,d=>d["Seq"]=3),cuts),"outra exportação");
   foreach(var w in new Dictionary<string,string>{{"campo repetido","{\"Corte1\":\""+moved+"\","+cuts.Substring(1)},{"Seq como texto",edit(cuts,d=>d["Seq"]="80")},{"sem Ultimo",edit(cuts,d=>d.Remove("Ultimo"))},{"cortado",cuts.Substring(0,cuts.Length/2)},{"vazio",""}})refuses("cortes.json com "+w.Key,folder(model,book,w.Value),"não podem ser lidos");
   var other=LearnDisk(LearnAt(Enumerable.Range(0,30).Select(i=>(double)i)).Select(e=>{e.Id="z"+e.Id;if(e.Data.ContainsKey("amostra"))e.Data["amostra"]="z"+e.Text("amostra");return e;}));string mine=folder(model,book,cuts),shot=LearnPhoto(mine);LearnSet z;string answer=LearnTry(other,mine,out z);Check(answer.Contains("outros registros")&&LearnPhoto(mine)==shot,"exportacao de outra base: "+answer);
   Check(LearnTry(other,folder(loose,free,null),out z).Contains("outros registros"),"sem estudo congelado, a pasta de outra base e refeita e avisada");
  }

  // New folder, unfinished folder and old folder with files missing are three different things.
  static void LearnFolderTest(){
   var s=LearnDisk(LearnAt(Enumerable.Range(0,40).Select(i=>(double)i)));string root=NewFolder();LearnSet set;int n=0;string[] outputs={"amostras.csv","resultados.csv","indicadores.csv","cobertura.csv","divisao.csv","dicionario.csv","prontidao.txt","manifesto.json"};
   string empty=Path.Combine(root,"vazia");Directory.CreateDirectory(empty);File.WriteAllText(Path.Combine(empty,"anotacoes.txt"),"do usuario");Check(LearnTry(s,empty,out set).Contains("Primeira exportação")&&File.ReadAllText(Path.Combine(empty,"anotacoes.txt"))=="do usuario","pasta nova, com um arquivo que nao e da exportacao");
   string study=Path.Combine(root,"estudo"),free=Path.Combine(root,"livre");LearnSet.Export(s,study,out set,true);LearnSet.Export(s,free,out set);
   Func<string,string[],string> without=(from,gone)=>{string to=Path.Combine(root,"t"+n++);CopyFolder(from,to);foreach(var f in gone)File.Delete(Path.Combine(to,f));return to;};Action<string,string,string> refuses=(what,to,reason)=>{string before=LearnPhoto(to),said=LearnTry(s,to,out set,true);Check(said.StartsWith("recusada")&&said.Contains(reason)&&said.Contains("Nada foi escrito")&&LearnPhoto(to)==before,what+": "+said);};
   refuses("estudo sem cortes nem manifesto",without(study,new[]{"cortes.json","manifesto.json"}),"sumiu");refuses("estudo sem cortes, manifesto e relatorio",without(study,new[]{"cortes.json","manifesto.json","prontidao.txt"}),"não há como saber");
   foreach(var only in outputs.Take(6))refuses("so restou "+only,without(study,outputs.Concat(new[]{"cortes.json"}).Where(f=>f!=only).ToArray()),"não há como saber");
   // Without frozen cuts, the report proves it, and the folder is made again.
   string back=without(free,new[]{"manifesto.json"});string said2=LearnTry(s,back,out set);Check(said2.Contains("escrito de novo")&&said2.Contains("não estava na pasta")&&!set.CutsFrozen,"pasta sem estudo, sem manifesto: refeita com aviso: "+said2);refuses("sem estudo, sem manifesto e sem relatorio",without(free,new[]{"manifesto.json","prontidao.txt"}),"não há como saber");
   // Files of the study that are missing are made again, with the same cuts.
   string division=File.ReadAllText(Path.Combine(study,"divisao.csv"));foreach(var gone in outputs){string to=without(study,new[]{gone});string said=LearnTry(s,to,out set);Check(said.Contains("mantidos")&&outputs.All(f=>File.Exists(Path.Combine(to,f)))&&File.ReadAllText(Path.Combine(to,"divisao.csv"))==division,"o estudo refaz "+gone+": "+said);}
  }

  // The program falls in the middle, or another program holds a file.
  static void LearnStoppedTest(){
   var s=LearnDisk(LearnAt(Enumerable.Range(0,40).Select(i=>(double)i)));string root=NewFolder();LearnSet set;string whole=Path.Combine(root,"inteira");LearnSet.Export(s,whole,out set,true);string free=Path.Combine(root,"livre");LearnSet.Export(s,free,out set);
   // First export: it stops when a file of it cannot be opened, and nothing was frozen.
   string to=Path.Combine(root,"x");Directory.CreateDirectory(Path.Combine(to,"cobertura.csv"));string said="aceita";try{LearnSet.Export(s,to,out set,true);}catch(Exception e){said=e.GetType().Name;}Check(said!="aceita","a primeira exportacao parou: "+said);Directory.Delete(Path.Combine(to,"cobertura.csv"));
   said=LearnTry(s,to,out set,true);Check(said.Contains("congelados nesta")&&File.ReadAllText(Path.Combine(to,"amostras.csv"))==File.ReadAllText(Path.Combine(whole,"amostras.csv")),"a exportacao que nem terminou recomeca, sem duvida sobre os cortes: "+said);
   // The cuts were written and the manifest was not.
   string half=Path.Combine(root,"meio");CopyFolder(whole,half);File.Copy(Path.Combine(free,"manifesto.json"),Path.Combine(half,"manifesto.json"),true);File.Copy(Path.Combine(free,"prontidao.txt"),Path.Combine(half,"prontidao.txt"),true);string cuts=File.ReadAllText(Path.Combine(half,"cortes.json"));
   Check(LearnTry(s,half,out set).Contains("mantidos")&&File.ReadAllText(Path.Combine(half,"cortes.json"))==cuts&&File.ReadAllText(Path.Combine(half,"divisao.csv"))==File.ReadAllText(Path.Combine(whole,"divisao.csv")),"queda logo depois de congelar: o estudo continua com os cortes gravados");
   // A table in use: the others keep what they had, also when everything would be written again.
   File.WriteAllText(Path.Combine(half,"indicadores.csv"),"");string before=LearnPhoto(half);string held=Path.Combine(half,"resultados.csv");said="aceita";using(new FileStream(held,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){try{LearnSet.Export(s,half,out set);}catch(IOException e){said=e.GetType().Name;}}
   Check(said!="aceita"&&LearnPhoto(half)==before,"tabela aberta em outro programa: nada muda: "+said);Check(LearnTry(s,half,out set).Contains("mantidos"),"e depois continua");
   Check(!Directory.GetFiles(half,"*.tmp").Any()&&!Directory.GetFiles(to,"*.tmp").Any(),"nenhum resto");
  }
 }
}
