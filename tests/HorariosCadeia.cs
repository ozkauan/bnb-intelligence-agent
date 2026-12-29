using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace BNBIntelligence {
 public partial class MainForm {
  // Runs a step as if the computer were in another time zone. It proves that the zone really changed, so it can never pass without testing anything.
  static void InZone(double hours,Action step){
   var zone=TimeZoneInfo.CreateCustomTimeZone("teste "+hours,TimeSpan.FromHours(hours),"teste","teste");const BindingFlags all=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
   var data=typeof(TimeZoneInfo).GetField("s_cachedData",all).GetValue(null);var place=data.GetType().GetField("m_localTimeZone",all)??data.GetType().GetField("_localTimeZone",all);var before=TimeZoneInfo.Local;
   try{place.SetValue(data,zone);var probe=new DateTime(2026,1,5,12,0,0,DateTimeKind.Unspecified);Check(TimeZoneInfo.Local.BaseUtcOffset==zone.BaseUtcOffset&&(probe-probe.ToUniversalTime()).TotalHours==hours,"o fuso do teste vale: "+hours+" "+(probe-probe.ToUniversalTime()).TotalHours);step();}
   finally{place.SetValue(data,before);}
  }
  static DateTime CellTime(string cell){return DateTime.Parse(cell.Trim('"'),CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal);}
  static void HoursTests(Dictionary<string,Action> to,FakeNet net){to["horarios fusos"]=()=>HoursZones(net);to["horarios relogio"]=()=>HoursClock(net);}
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
     // A node without the Date header, before the clock is known: the age is unknown, and never zero.
     WorldClock.Reset();WorldClock.Received=d=>"";f=new FakeNodes{AheadSeconds=off};a=Access(net,f);x=a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(CA)}});Check(x.Ok&&!x.Stamp.Age.HasValue&&x.Stamp.BlockAt.HasValue,"sem referencia, a idade e desconhecida");
    }finally{WorldClock.Received=real;net.WorldAhead=0;net.Spare=null;SpareAccess.Wait=700;PublicApi.SpareTimeout=8000;net.ResetChain();net.Pools.Clear();PublicApi.ResetLimits();WorldClock.Reset();DiagnosticsLog.Close();}Directory.Delete(dir,true);
   }
  }
 }
}
