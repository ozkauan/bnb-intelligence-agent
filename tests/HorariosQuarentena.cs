// The hour of a block inside the quarantine of an open position. This file uses only what build 526 already had, so the same scenario runs over its code too.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace BNBIntelligence {
 public partial class MainForm {
  // Runs a step as if the computer were in another time zone. It proves that the zone really changed, so it can never pass without testing anything.
  static void InZone(double hours,Action step){
   var zone=TimeZoneInfo.CreateCustomTimeZone("teste "+hours,TimeSpan.FromHours(hours),"teste","teste");const BindingFlags all=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
   var data=typeof(TimeZoneInfo).GetField("s_cachedData",all).GetValue(null);var place=data.GetType().GetField("m_localTimeZone",all)??data.GetType().GetField("_localTimeZone",all);var before=TimeZoneInfo.Local;
   // .NET Framework keeps the difference used by DateTime.Now apart from the local zone. Both change together, as in a real computer.
   var now=data.GetType().GetField("m_oneYearLocalFromUtc",all);object kept=now==null?null:now.GetValue(data);
   try{place.SetValue(data,zone);if(now!=null)now.SetValue(data,now.FieldType.GetConstructors(all).Single(c=>c.GetParameters().Length==3).Invoke(new object[]{DateTime.UtcNow.Year,TimeSpan.FromHours(hours),null}));var probe=new DateTime(2026,1,5,12,0,0,DateTimeKind.Unspecified);Check(TimeZoneInfo.Local.BaseUtcOffset==zone.BaseUtcOffset&&(probe-probe.ToUniversalTime()).TotalHours==hours,"o fuso do teste vale: "+hours+" "+(probe-probe.ToUniversalTime()).TotalHours);Check(Math.Abs((DateTime.Now.ToUniversalTime()-DateTime.UtcNow).TotalSeconds)<5,"a hora local do teste segue o mesmo fuso: "+hours+" "+DateTime.Now.ToUniversalTime().ToString("o"));step();}
   finally{place.SetValue(data,before);if(now!=null)now.SetValue(data,kept);}
  }
  // Everything the engine decides and everything that is saved, with each time as the number of hours until now. A time saved three hours off would appear here.
  string CaseTrace(string step){
   var p=books[W].Positions.FirstOrDefault();var x=p==null?null:SuspectPool(p);string risk="";InBook(W,()=>risk=RiskStop()??"livre");
   string line=step+"|"+books[W].Positions.Count+"|"+books[W].History.Count+"|"+(x!=null)+"|"+(p!=null&&Isolated(p))+"|"+(p!=null&&Drained(p)!=null)+"|"+(p!=null&&MarkValue(p).HasValue)+"|"+risk+"|"+(x==null?"":PoolState(x)+" "+x.Count+" "+x.BackCount)+"|"+Math.Round(books[W].Cash,6);
   return line+"|"+Regex.Replace(Regex.Replace(js.Serialize(books[W]),@"\\/Date\((-?\d+)\)\\/",m=>"h"+Math.Round((new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(double.Parse(m.Groups[1].Value))-DateTime.UtcNow).TotalHours*4)/4),"[0-9a-f]{32}|\"(SuspectMinutes|Revision)\":[0-9.]+|\"MinutesHeld\":0[.][0-9E-]+|(?<=[{])\"M\":0([.]0[0-9])?(?=,\"P\")|\"[A-Za-z]*AgeMs\":[0-9]{1,4}([.][0-9E-]+)?(?=[,}])","")+"\n";
  }
  // before = the proof as build 526 made it, with the same instant and no time zone.
  static string CaseRun(FakeNet net,bool before){
   PublicApi.ResetLimits();PublicApi.ResetGecko();WorldClock.Reset();net.ResetChain();net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string data=NewFolder();var all=new StringBuilder();
   Action<MainForm> ask=f=>{f.Ask();foreach(var x in f.emptyPools.Values)if(before&&x.Proof!=null)x.Proof.Seen=DateTime.SpecifyKind(x.Proof.Seen,DateTimeKind.Unspecified);};
   Action<MainForm,double> back=(f,s)=>{foreach(var x in f.emptyPools.Values){x.Back=x.Back.AddSeconds(-s);x.BackKept=x.BackKept.AddSeconds(-s);x.BackLast=x.BackLast.AddSeconds(-s);}};
   // Quarantine, with a proof that the pool still has a balance, and a restart in the middle of it.
   using(var f=Open(data)){f.Hold(W);f.Pass();pool.Liquidity=0;f.Pass();all.Append(f.CaseTrace("suspeita"));f.Elapse(31);f.Pass();net.Reserve=9e17;ask(f);f.Pass();all.Append(f.CaseTrace("quarentena com prova"));f.SaveAll();f.closing=true;}
   using(var f=Open(data)){all.Append(f.CaseTrace("reaberto"));Check(f.emptyPools.Count==1&&f.emptyPools.Values.All(x=>x.Proof==null),"a prova do bloco nao e gravada: depois de reabrir ela e lida outra vez");f.Pass();ask(f);f.Pass();all.Append(f.CaseTrace("prova nova"));
    // The pool comes back without trades: each copy counts only with a proof read after the last observation, which compares the hour of the block with the hour of the quote.
    pool.Liquidity=50000;pool.Volume=0;pool.Buys=pool.Sells=0;f.Pass();all.Append(f.CaseTrace("volta"));for(int i=0;i<2;i++){back(f,31);net.Block++;ask(f);all.Append(f.CaseTrace("prova "+i));f.Pass();all.Append(f.CaseTrace("copia "+i));}Check(f.books[W].Positions[0].Suspicion==null,"a prova posterior libera");f.SaveAll();f.closing=true;}
   // The pool ends for good: two nodes prove it, before and after another restart.
   pool.Volume=20000;pool.Buys=50;pool.Sells=10;using(var f=Open(data)){f.Pass();all.Append(f.CaseTrace("liberado e reaberto"));pool.Liquidity=0;net.Reserve=0;f.Pass();foreach(var x in f.emptyPools.Values)x.Checked=DateTime.MinValue;ask(f);all.Append(f.CaseTrace("vazio uma vez"));f.SaveAll();f.closing=true;}
   using(var f=Open(data)){all.Append(f.CaseTrace("vazio e reaberto"));f.Pass();foreach(var x in f.emptyPools.Values)x.First=x.First.AddSeconds(-12);f.Pass();f.Pass();ask(f);all.Append(f.CaseTrace("perda provada"));f.Pass();all.Append(f.CaseTrace("depois da perda"));f.SaveAll();f.closing=true;}
   using(var f=Open(data)){all.Append(f.CaseTrace("fim"));f.closing=true;}Directory.Delete(data,true);net.ResetChain();net.Pools.Clear();PublicApi.ResetLimits();return all.ToString();
  }
  static void HoursCase(FakeNet net){
   string first=null;foreach(double zone in new[]{-3.0,9})InZone(zone,()=>{foreach(bool before in new[]{true,false}){string now=CaseRun(net,before);if(first==null){first=now;string to=Environment.GetEnvironmentVariable("BNB_QUARENTENA");if(!string.IsNullOrEmpty(to))File.WriteAllText(to,now);}string other=first.Split('\n').Zip(now.Split('\n'),(a,b)=>a==b?null:a+"\n   "+b).FirstOrDefault(x=>x!=null);Check(now==first,"fuso "+zone+", prova "+(before?"sem fuso, como na 526":"em UTC")+": mesmas decisoes e mesma carteira gravada"+(other==null?"":"\n   "+other));}});
   Check(first.Split('\n').Length==16&&first.Contains("depois da perda|0|")&&first.Contains("quarentena com prova|1|1|True|True"),"o cenario passa pela quarentena, pela volta e pela perda: "+first.Split('\n').Length);
  }
 }
}
