using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 public partial class MainForm {
  // An empty value has no quotes, and a text may have a comma or a quote inside.
  static string[] ForensicCells(string l){var list=new List<string>();var b=new StringBuilder();bool inside=false;for(int i=0;i<l.Length;i++){char c=l[i];if(inside){if(c!='"')b.Append(c);else if(i+1<l.Length&&l[i+1]=='"'){b.Append(c);i++;}else inside=false;}else if(c=='"')inside=true;else if(c==','){list.Add(b.ToString());b.Clear();}else b.Append(c);}list.Add(b.ToString());return list.ToArray();}
  // Testes.exe --forense <folder of an extracted diagnostic> <empty folder> <cut, UTC> [antes]
  // Gives the recorded quotes to the same study that runs in the program, in the order in which they arrived. The limits of F1 were chosen with "antes", that never reads what came after the cut.
  // Only totals leave it. A wallet, a creator or a code family is not in the recorded quotes, so their signals say "not measured".
  internal static int ForensicTool(string from,string to,string cutText,bool before){
   Directory.CreateDirectory(to);if(Directory.GetFileSystemEntries(to).Length>0){Console.WriteLine("A pasta de saida precisa estar vazia.");return 1;}var cut=History.Time(cutText);if(cut==DateTime.MinValue){Console.WriteLine("Data limite invalida.");return 1;}
   var born=new Dictionary<string,DateTime>();var name=new Dictionary<string,string>();var rows=new List<PoolSight>();Func<string,double?> n=s=>{double v;return double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out v)?(double?)v:null;};
   foreach(var path in Directory.GetFiles(from,"*.csv",SearchOption.AllDirectories)){
    string file=Path.GetFileName(path);bool quotes=file.StartsWith("quotes",StringComparison.Ordinal);if(!quotes&&!file.StartsWith("token_lifecycle",StringComparison.Ordinal))continue;
    using(var r=new StreamReader(path,Encoding.UTF8)){
     string l=r.ReadLine();if(l==null)continue;var head=l.TrimStart('\uFEFF').Split(',').ToList();Func<string,int> at=x=>head.IndexOf(x);int ca=at("ca"),pair=at("par"),dex=at("dex"),seen=at("cotacao_utc"),token=at("token"),age=at("idade_min"),kind=at("tipo_pool"),valid=at("identidade_valida"),price=at("preco"),cap=at("mc"),liq=at("liquidez"),vol=at("vol5m"),buys=at("buy5m"),sells=at("sell5m");
     if(ca<0||pair<0||dex<0||seen<0||kind<0||(quotes?valid<0||liq<0||vol<0:age<0||token<0))continue; // another file with a similar name
     while((l=r.ReadLine())!=null){
      var v=ForensicCells(l);if(v.Length!=head.Count||!PublicApi.IsAddress(v[ca])||v[pair]=="")continue;var time=History.Time(v[seen]);if(time==DateTime.MinValue||before&&time>=cut)continue;string key=new AssetKey(v[ca],v[pair],v[dex]).ToString();
      if(!quotes){name[key]=v[token];var a=n(v[age]);DateTime was;if(a.HasValue){var b=time.AddMinutes(-Math.Min(a.Value,1e7));if(!born.TryGetValue(key,out was)||b<was)born[key]=b;}continue;}
      bool empty=v[kind]=="Sem liquidez/ID"&&!(n(v[liq])>0);if(!empty&&v[valid]!="True")continue;rows.Add(new PoolSight{Asset=new AssetKey(v[ca],v[pair],v[dex]),At=time,Price=n(v[price]),Cap=n(v[cap]),Liquidity=n(v[liq]),Volume=n(v[vol]),Buys=n(v[buys]),Sells=n(v[sells]),Empty=empty});
     }
    }
   }
   // The hour of creation and the name do not change: the program also has them with each quote.
   foreach(var q in rows){DateTime b;string s;string key=q.Asset.ToString();if(born.TryGetValue(key,out b))q.Age=Math.Max(0,(q.At-b).TotalMinutes);if(name.TryGetValue(key,out s))q.Symbol=s;}
   rows=rows.OrderBy(q=>q.At).ToList();Console.WriteLine(rows.Count+" leituras de "+rows.Select(q=>q.Asset.ToString()).Distinct().Count()+" pools");
   int told=0;long size=0;var study=new ForensicStudy(Path.Combine(to,"casos")){Tell=(a,i)=>{string flaw=StudyReading.Flaw(i);if(flaw!=null)throw new InvalidDataException(i.Key+": "+flaw);told++;},Ask=(a,k)=>null,Proofs=()=>new List<KeyValuePair<AssetKey,StudyReading>>()};Directory.CreateDirectory(Path.Combine(to,"casos"));
   var w=System.Diagnostics.Stopwatch.StartNew();for(int i=0;i<rows.Count;){var now=rows[i].At;int j=i;while(j<rows.Count&&(rows[j].At-now).TotalSeconds<5)j++;study.Replay(rows.GetRange(i,j-i).ToArray(),rows[j-1].At);i=j;}
   if(rows.Count>0)study.Replay(new PoolSight[0],rows.Last().At.AddMinutes(CaseBook.WindowMinutes+1));study.Close();size=study.Book.Disk();
   var old=study.Book.Ended.Where(c=>c.Opened<cut).ToArray();var fresh=study.Book.Ended.Where(c=>c.Opened>=cut).ToArray();var sets=new List<KeyValuePair<string,ForensicCase[]>>{new KeyValuePair<string,ForensicCase[]>("ajuste",old)};if(!before)sets.Add(new KeyValuePair<string,ForensicCase[]>("validacao",fresh));
   foreach(var s in sets.ToArray())sets.Add(new KeyValuePair<string,ForensicCase[]>(s.Key+" (menos de 15 min)",s.Value.Where(c=>c.Age<15).ToArray()));
   File.WriteAllLines(Path.Combine(to,"sinais.csv"),new[]{SignalMeter.Header}.Concat(sets.SelectMany(s=>SignalMeter.Csv(s.Key,s.Value).Select(x=>x))).ToArray(),new UTF8Encoding(true));
   foreach(var s in sets){Console.WriteLine("\n==== "+s.Key);Console.WriteLine(SignalMeter.Text(s.Value));}
   Console.WriteLine(study.Judged+" avaliacoes em "+w.Elapsed.TotalSeconds.ToString("0.0")+" s, "+told+" leituras publicadas, "+(size/1024)+" KB em disco");Directory.Delete(Path.Combine(to,"casos"),true);return study.Faults==0?0:1;
  }
 }
}
