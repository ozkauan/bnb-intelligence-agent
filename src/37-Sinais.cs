using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 public class SignalSet{
  public double? Vwap,High,Low,VolRatio,Trend5;
  public List<string> Names=new List<string>();public List<string> Alerts=new List<string>();
 }
 public static partial class ResearchTests{
  public static string TextStats(IEnumerable<string> sample){
   var lines=sample.Where(x=>!string.IsNullOrWhiteSpace(x)).Take(500).Select(x=>Regex.Replace(x.ToLowerInvariant(),@"https?://\S+|@\w+|\s+"," ").Trim()).Where(x=>x.Length>0).ToArray();
   var terms=lines.SelectMany(x=>Regex.Matches(x,@"[\u4e00-\u9fff]{2,12}|[a-z0-9á-ú]{3,24}").Cast<Match>().Select(m=>m.Value).Distinct()).Where(x=>!(" the for com que and this you para uma from ").Contains(" "+x+" ")).GroupBy(x=>x).OrderByDescending(g=>g.Count()).Take(12);
   return "Textos "+lines.Length+" • repetidos após normalização "+(lines.Length-lines.Distinct().Count())+"\nTermos por texto • "+string.Join("   ",terms.Select(g=>g.Key+" ×"+g.Count()))+"\nFrequência não confirma interesse orgânico ou autoria.";
  }
  public static SignalSet Analyze(Token t,double? previousLiquidity,bool watched){
   var s=new SignalSet();var a=t.FreshChart?t.Bars:null;
   if(a!=null&&a.Length>=12&&a.Skip(1).Select((v,i)=>v.Time-a[i].Time).All(x=>x==60)){
    var z=a.Last();var p=a[a.Length-2];var prev=a.Skip(a.Length-12).Take(10).ToArray();
    double h=prev.Max(x=>x.High),l=prev.Min(x=>x.Low),vol=a.Sum(x=>x.Volume),mean=prev.Average(x=>x.Volume);
    s.High=h;s.Low=l;if(vol>0)s.Vwap=a.Sum(x=>x.Volume*(x.High+x.Low+x.Close)/3)/vol;
    if(mean>0)s.VolRatio=z.Volume/mean;
    s.Trend5=100*(z.Close/a[a.Length-6].Close-1);
    if(z.Close>Math.Max(h,p.High)&&s.VolRatio>=1.5)s.Names.Add("Breakout");
    if(p.Close>h&&z.Low<=h*1.01&&z.Close>=h)s.Names.Add("Reteste");
    if(s.Trend5>0&&z.Close<p.Close&&z.Close>=s.Vwap)s.Names.Add("Pullback");
    if(p.Low<l&&z.Close>l&&z.Close>p.High)s.Names.Add("Reversão");
    if(prev.Last().Close>prev.First().Close*1.08&&p.Close<h*.97&&z.Close>h)s.Names.Add("Segunda onda");
    if(s.VolRatio>=2)s.Names.Add("Pico de volume");
    if(t.Age>=1440&&s.VolRatio>=3&&s.Trend5>5)s.Names.Add("Revival");
    if(z.High>h&&z.Close<h)s.Alerts.Add("Falso rompimento possível");
    if(z.Close>p.Close&&z.Volume<p.Volume*.65)s.Alerts.Add("Preço sobe com redução de volume");
    if(z.Low<l&&z.Close>l&&s.VolRatio>1.5)s.Alerts.Add("Recuperação após perda do suporte");
    if(s.Trend5>=25)s.Alerts.Add("Aceleração em 5 min");
    if(z.High-z.Close>(z.High-z.Low)*.6&&s.VolRatio>2)s.Alerts.Add("Rejeição com volume elevado");
   }
   if(watched)s.Names.Add("Carteiras observadas");
   if(t.ManualSource==null&&t.NarrativeScore>=65&&t.VolumeGrowth>0)s.Names.Add("Narrativa");
   if(t.FreshMigration&&t.Migrated==true)s.Names.Add("Migração");
   if(previousLiquidity>0&&t.Liquidity>=previousLiquidity*1.15)s.Names.Add("Liquidez crescente");
   return s;
  }
 }
}
