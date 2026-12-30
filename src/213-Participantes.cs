using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // Who made the volume of a pool, out of what the study of wallets already read. It asks nothing. Wallets that the study joined count as one participant.
 public static class Participants {
  public const string Rules="participantes-1";public const int Kept=20,LeastPeople=5,Shared=3;const string Source="BNB Chain, compradores e vendedores lidos";
  static bool Person(ChainWallet w){return ChainPlaces.People(w.Kind);}
  // The first buyers, to recognise the same people in another token. An address that serves many people is not one of them.
  public static string[] First(ChainReport r){if(r==null||r.Missing!=null)return new string[0];return r.Wallets.Where(w=>Person(w)&&w.FirstBuy.HasValue&&w.EarlyBought>0&&!Service(r.Facts,w.Address)).OrderBy(w=>w.FirstBuy).ThenBy(w=>w.Address,StringComparer.Ordinal).Take(Kept).Select(w=>w.Address.ToLowerInvariant()).ToArray();}
  static bool Service(ChainFacts f,string a){long n;return f.Nonces.TryGetValue(a,out n)&&n>=ChainAnalysis.ServiceNonce;}
  public static List<StudyReading> Of(ChainReport r,long? block,double? coverage){
   var list=new List<StudyReading>();var keys=new[]{"participantes_efetivos_n","participantes_maior_pct","volume_mesmas_carteiras_pct"};string why=r==null?"as carteiras não foram lidas":r.Missing;var name=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   if(why==null){int g=0;foreach(var x in r.Groups){g++;foreach(var m in x.Members)name[m]="grupo "+g;}}
   var who=why!=null?null:r.Wallets.Where(w=>Person(w)&&w.Bought+w.Sold>0).GroupBy(w=>{string n;return name.TryGetValue(w.Address,out n)?n:w.Address;}).Select(x=>new{Bought=x.Sum(w=>w.Bought),Sold=x.Sum(w=>w.Sold)}).ToArray();
   if(why==null&&who.Length<LeastPeople)why="menos de "+LeastPeople+" participantes lidos";if(why!=null){foreach(var k in keys)list.Add(new StudyReading{Key=k,State=ReadingState.Unknown,Why=why,Source=Source,Rules=Rules});return list;}
   double all=who.Sum(x=>x.Bought+x.Sold);Action<string,double,string> put=(k,v,limits)=>list.Add(new StudyReading{Key=k,Value=v,State=ReadingState.Estimated,Source=Source,Block=block,Coverage=coverage,Trust=Trust.Low,Limits=limits,Rules=Rules});
   put(keys[0],1/who.Sum(x=>Math.Pow((x.Bought+x.Sold)/all,2)),"quantos participantes iguais dariam a mesma concentração; "+who.Length+" lidos, com os grupos do estudo de carteiras contando como um");
   put(keys[1],100*who.Max(x=>x.Bought+x.Sold)/all,"parte do volume, em tokens, do maior participante no período lido");
   put(keys[2],100*who.Sum(x=>2*Math.Min(x.Bought,x.Sold))/all,"volume que as mesmas carteiras compraram e venderam; quem opera de verdade também compra e vende, e quem usa carteiras sem ligação conhecida não aparece");return list;
  }
 }
}
