using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace BNBIntelligence {
 public partial class MainForm {
  static DateTime CellTime(string cell){return DateTime.Parse(cell.Trim('"'),CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal);}
  static void HoursTests(Dictionary<string,Action> to,FakeNet net){to["horarios fusos"]=()=>HoursZones(net);to["horarios relogio"]=()=>HoursClock(net);to["horarios bloco"]=()=>HoursBlock(net);to["horarios quarentena"]=()=>HoursCase(net);}
  static readonly double[] Zones={-3,5.5,14,-8,0};
  static void HoursZones(FakeNet net){
   var noon=new DateTime(2026,1,5,12,0,0,DateTimeKind.Unspecified);
   foreach(var zone in Zones)InZone(zone,()=>{
    Check(CellTime(DiagnosticsLog.Cell(noon))==new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc),"hora sem fuso e UTC em qualquer computador: "+zone);Check((noon.ToUniversalTime()-noon).TotalHours==-zone,"a conversao antiga deslocava "+-zone+" horas");
    var utc=DateTime.SpecifyKind(noon,DateTimeKind.Utc);Check(CellTime(DiagnosticsLog.Cell(utc))==utc&&CellTime(DiagnosticsLog.Cell(utc.ToLocalTime()))==utc&&DiagnosticsLog.Cell(DateTime.MinValue).Trim('"')=="","hora com fuso continua igual");
    string dir=NewFolder();net.ResetChain();net.Pools.Clear();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});PublicApi.ResetLimits();WorldClock.Reset();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"logs"));
    try{
     net.Reserve=0;var before=DateTime.UtcNow;var p=PublicApi.PoolReserve(Quote(PoolA,1));var after=DateTime.UtcNow;Check(p.Empty==true&&p.Seen>before.AddSeconds(-3)&&p.Seen<=after,"o motor recebe a mesma hora em todo fuso");DiagnosticsLog.Close();
     var rows=HoursRows(dir);Check(rows.Length==2,"dois nos");foreach(var r in rows){Func<string,DateTime> at=k=>CellTime(r[k]);Check(Math.Abs((at("bloco_utc")-at("data_utc")).TotalSeconds)<5&&at("bloco_original_utc")==at("bloco_utc")&&at("recebido_utc")>=before.AddSeconds(-1)&&at("recebido_utc")<=after.AddSeconds(1)&&at("recebido_ajustado_utc")==at("recebido_utc"),"pool_reserve sem deslocamento no fuso "+zone+": "+r["bloco_utc"]+" "+r["data_utc"]);Check(double.Parse(r["idade_efetiva_s"],CultureInfo.InvariantCulture)<5&&double.Parse(r["latencia_ms"],CultureInfo.InvariantCulture)>=0&&r["ajuste_relogio_s"]=="0","idade, latencia e ajuste");}
     // The experimental access keeps the five times apart, with the same meaning in every zone.
     var f=new FakeNodes();var a=Access(net,f);before=DateTime.UtcNow;var x=a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(CA)}});Check(x.Ok&&new[]{x.Stamp.BlockAt.Value,x.Stamp.AskedAt,x.Stamp.ReceivedAt,x.Stamp.AdjustedAt}.All(d=>d.Kind==DateTimeKind.Utc&&Math.Abs((d-before).TotalSeconds)<6)&&Math.Abs(x.Stamp.Age.Value)<4,"acesso experimental no fuso "+zone);
    }finally{net.Spare=null;SpareAccess.Wait=700;PublicApi.SpareTimeout=8000;net.ResetChain();net.Pools.Clear();PublicApi.ResetLimits();WorldClock.Reset();DiagnosticsLog.Close();}Directory.Delete(dir,true);
   });
  }
  static Dictionary<string,string>[] HoursRows(string dir){var lines=Directory.GetFiles(Path.Combine(dir,"logs"),"pool_reserve.csv",SearchOption.AllDirectories).SelectMany(File.ReadAllLines).ToArray();var names=lines[0].Split(',');return lines.Skip(1).Select(l=>System.Text.RegularExpressions.Regex.Matches(l,"(?:\"((?:[^\"]|\"\")*)\"|([^,\"]*))(?:,|$)").Cast<System.Text.RegularExpressions.Match>().Take(names.Length).Select((m,i)=>new{v=m.Groups[1].Value+m.Groups[2].Value,i}).ToDictionary(z=>names[z.i],z=>z.v)).ToArray();}
  // The clock of the computer 190 seconds late, 190 ahead, and right.
  static void HoursClock(FakeNet net){
   var real=WorldClock.Received;
   foreach(double off in new[]{190.0,-190.0,0.0}){
    string dir=NewFolder();net.ResetChain();net.Pools.Clear();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});PublicApi.ResetLimits();WorldClock.Reset();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"logs"));
    try{
     net.WorldAhead=off;net.Reserve=0;WorldClock.Received=d=>DateTime.UtcNow.AddSeconds(off).ToString("r",CultureInfo.InvariantCulture);
     // Before two servers answered, the difference is unknown. The access then uses the time that the node wrote in its own answer.
     var f=new FakeNodes{AheadSeconds=off};var a=Access(net,f);var x=a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(CA)}});Check(!WorldClock.Behind().HasValue&&x.Ok&&Math.Abs(x.Stamp.Age.Value)<4&&Math.Abs((x.Stamp.AdjustedAt-x.Stamp.ReceivedAt).TotalSeconds-off)<3,"relogio errado e ainda desconhecido: idade "+x.Stamp.Age);
     for(int i=0;i<3;i++)PublicApi.PoolReserve(Quote(PoolA,1));Check(Math.Abs(WorldClock.Behind().Value-off)<3,"diferenca medida "+WorldClock.Behind());
     var p=PublicApi.PoolReserve(Quote(PoolA,1));Check(p.Empty==true&&Math.Abs((DateTime.UtcNow-p.Seen).TotalSeconds)<6,"a hora que o motor usa fica no relogio do computador");DiagnosticsLog.Close();
     var r=HoursRows(dir).Last();double num=double.Parse(r["ajuste_relogio_s"],CultureInfo.InvariantCulture);Check(Math.Abs(num-off)<3&&Math.Abs((CellTime(r["bloco_original_utc"])-CellTime(r["recebido_utc"])).TotalSeconds-off)<5&&Math.Abs((CellTime(r["recebido_ajustado_utc"])-CellTime(r["bloco_original_utc"])).TotalSeconds)<5&&Math.Abs(double.Parse(r["idade_efetiva_s"],CultureInfo.InvariantCulture))<5,"original, recebida e ajustada nao se confundem: "+num+" "+r["idade_efetiva_s"]);
     x=a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(PoolA)}});Check(x.Ok&&Math.Abs(x.Stamp.Age.Value)<4&&Math.Abs((x.Stamp.AdjustedAt-x.Stamp.ReceivedAt).TotalSeconds-off)<3,"com a diferenca conhecida: "+x.Stamp.Age);
     // A node without the Date header, before the clock is known: nobody can say that its newest block is the one of now. The computer alone is not a reference.
     WorldClock.Reset();WorldClock.Received=d=>"";f=new FakeNodes{AheadSeconds=off};a=Access(net,f);x=a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(CA)}});Check(x.Issue==AskIssue.Transient&&x.Values.Length==0&&x.Why.Contains("sem referência de hora")&&a.Nodes.All(n=>n.Budget.Rate>SpareBudget.Floor&&!n.HeadAge.HasValue),"sem referencia, o bloco mais novo nao vale, e o no nao leva a culpa: "+x.Issue+" "+x.Why);
     // A block that the study chose is a fact of the past. It is read, and its age stays unknown.
     x=a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(CA)},Block=f.Head-3});Check(x.Ok&&!x.Stamp.Age.HasValue&&x.Stamp.BlockAt.HasValue,"bloco escolhido, sem referencia: idade desconhecida, e nao zero");
    }finally{WorldClock.Received=real;net.WorldAhead=0;net.Spare=null;SpareAccess.Wait=700;PublicApi.SpareTimeout=8000;net.ResetChain();net.Pools.Clear();PublicApi.ResetLimits();WorldClock.Reset();DiagnosticsLog.Close();}Directory.Delete(dir,true);
   }
  }
  // Is the newest block of a node the one of now? With the computer right, 190 s late and 190 s ahead, and with the clock of the network already known or not.
  static void HoursBlock(FakeNet net){
   var real=WorldClock.Received;Func<double,string> date=s=>DateTime.UtcNow.AddSeconds(s).ToString("r",CultureInfo.InvariantCulture);
   foreach(double off in new[]{0.0,190.0,-190.0})foreach(bool known in new[]{true,false}){
    string at=" (computador "+(-off)+" s, relogio da rede "+(known?"conhecido":"desconhecido")+")";double t=0;FakeNodes f=null;SpareAccess a=null;
    Action open=()=>{f=new FakeNodes{AheadSeconds=off};Access(net,f);a=new SpareAccess(()=>true,null,()=>t);};Func<string,long?,ChainAnswer> read=(who,block)=>a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(who)},Block=block});
    try{
     WorldClock.Reset();WorldClock.Received=d=>date(off);if(known)foreach(var h in new[]{"a.exemplo","b.exemplo","c.exemplo"})WorldClock.Observe(h,"x",null,TimeSpan.Zero);Check(WorldClock.Behind().HasValue==known,"referencia"+at);
     open();var x=read(CA,null);Check(x.Ok&&x.Node.Contains("48.club")&&Math.Abs(x.Stamp.Age.Value)<4,"no em dia"+at+": "+x.Why);
     foreach(double wrong in new[]{12.0,-20.0}){open();f.Off["48.club"]=wrong;x=read(CA,null);Check(x.Ok&&x.Node.Contains("48.club")&&Math.Abs(x.Stamp.Age.Value+wrong)<4,"dentro da folga, com a idade certa "+wrong+at+": "+x.Stamp.Age);}
     foreach(double wrong in new[]{25.0,300,1e7,-40,-300,-1e9}){
      open();f.Off["48.club"]=wrong;x=read(CA,null);Check(x.Ok&&x.Node.Contains("pocket")&&Math.Abs(x.Stamp.Age.Value)<4&&a.Nodes[0].Head==null&&a.Nodes[0].HeadAge.HasValue,"bloco com "+wrong+" s: outra fonte responde"+at+" "+x.Node+" "+x.Why);Check(wrong<0||a.Nodes[0].Top==0,"o bloco do futuro nao vira o mais novo de todos");
      open();f.Off["club"]=f.Off["pocket"]=wrong;x=read(CA,null);Check(x.Issue==AskIssue.Transient&&x.Values.Length==0&&x.Stamp==null&&x.Why.Contains(wrong>0?"no futuro":"nó atrasado"),"todas assim: desconhecido"+at+": "+x.Why);
     }
     // A block that was chosen, and the last block of a list of events, cannot be of the future either. The past is accepted, because it was asked for.
     open();f.Off["48.club"]=300;x=read(CA,f.Head-2);Check(x.Ok&&x.Node.Contains("pocket"),"bloco escolhido com hora futura"+at+": "+x.Why);open();x=read(CA,f.Head-120);Check(x.Ok&&x.Stamp.Age>45,"bloco antigo escolhido vale, com a sua idade"+at+": "+x.Why);
     open();Check(a.Logs(new LogRequest{Study="x",Address=PoolA,From=f.Head-9,To=f.Head-8}).Ok,"eventos"+at);f.Off["blockmachine"]=300;var log=a.Logs(new LogRequest{Study="x",Address=PoolA,From=f.Head-7,To=f.Head-6});Check(log.Ok&&log.Node.Contains("pocket"),"eventos ate um bloco do futuro nao valem"+at+": "+log.Why);
     // The same block asked again by a node that stopped: the answer comes from the memory, and its age is the one of now.
     open();x=read(CA,null);f.Off["48.club"]=-20;t+=4;x=read(CA,null);Check(x.Ok&&x.Cached&&x.Stamp.Age>16&&x.Stamp.Age<25,"da memoria, a idade nao fica congelada"+at+": "+x.Stamp.Age);
     // An answer in two parts is known only when the second one arrives.
     open();x=read(CA,null);Thread.Sleep(60);var second=DateTime.UtcNow;x=a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(CA),Balance(PoolB)}});Check(x.Ok&&!x.Cached&&f.Asked.Count==3&&x.Stamp.ReceivedAt>=second&&x.Stamp.AskedAt>=second.AddMilliseconds(-20),"o que chegou depois nao recebe a hora da primeira parte"+at);var got=x.Stamp.ReceivedAt;x=a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(CA),Balance(PoolB)}});Check(x.Cached&&x.Stamp.ReceivedAt==got,"nem quando vem toda da memoria"+at);
     // The hour is missing only in the second answer: the one of the newest block, read a moment before, is the reference.
     open();int n=0;WorldClock.Received=d=>n++==0?date(off):"";x=read(CA,null);Check(x.Ok&&Math.Abs(x.Stamp.Age.Value)<4&&Math.Abs((x.Stamp.AdjustedAt-x.Stamp.ReceivedAt).TotalSeconds-off)<3,"resposta sem hora depois de outra com hora"+at+": "+x.Stamp.Age);
     // The node writes a wrong hour. With the clock of the network known, it changes nothing. Without it, the reading is refused, and never taken as current.
     foreach(double wrong in new[]{3600.0,-3600}){open();WorldClock.Received=d=>date(off+wrong);x=read(CA,null);Check(known?x.Ok&&Math.Abs(x.Stamp.Age.Value)<4:!x.Ok&&x.Issue==AskIssue.Transient,"no com o proprio relogio errado "+wrong+at+": "+x.Why);}
     // No hour at all.
     open();WorldClock.Received=d=>"";x=read(CA,null);Check(known?x.Ok&&Math.Abs(x.Stamp.Age.Value)<4:x.Issue==AskIssue.Transient&&x.Why.Contains("sem referência de hora"),"resposta sem hora"+at+": "+x.Why);log=a.Logs(new LogRequest{Study="x",Address=PoolA,From=f.Head-9,To=f.Head-8});Check(log.Ok==known,"eventos sem referencia de hora"+at+": "+log.Why);
    }finally{WorldClock.Received=real;net.Spare=null;SpareAccess.Wait=700;PublicApi.SpareTimeout=8000;WorldClock.Reset();}
   }
  }
 }
}
