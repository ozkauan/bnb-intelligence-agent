using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // One warning of the catalogue. Observed = it counts something that was seen. Inferred = it says that something looks like something else.
 public sealed class ForensicSignal {public string Key,Title;public bool Observed;}
 public sealed class ForensicView {public readonly List<StudyReading> Readings=new List<StudyReading>();public readonly Dictionary<string,bool> Alarms=new Dictionary<string,bool>(StringComparer.Ordinal);}

 // The signals of front F: only arithmetic over what was already received and over cases whose end was already known. It blocks nothing, and the engine does not see it.
 public static class ForensicSignals {
  // The limits were chosen in the older part of the recorded quotes and frozen before the newer part was read. A new limit is a new version.
  public const string Rules="F1";public const int Platform=20,Neighbours=25,LeastNeighbours=15,SameName=3,LeastCases=30;
  public const string Quotes="cotações recebidas",Cases="casos vistos por este programa";
  public static readonly ForensicSignal[] All={
   new ForensicSignal{Key="idade",Title="Só a idade: pool com menos de 15 min",Observed=true}, // the simple rule. A signal that does not beat it adds nothing
   new ForensicSignal{Key="molde",Title="Mesmo valor inicial de 10 ou mais colapsos",Observed=true},
   new ForensicSignal{Key="homonimos",Title="Nome igual ao de 2 ou mais colapsos",Observed=true},
   new ForensicSignal{Key="sem_venda",Title="20 compras e nenhuma venda",Observed=true},
   new ForensicSignal{Key="lado_unico",Title="Mais de 95% dos negócios de um lado",Observed=true},
   new ForensicSignal{Key="volume",Title="Dois indícios de volume artificial"},
   new ForensicSignal{Key="liquidez",Title="Liquidez caiu 20% sem o preço explicar"},
   new ForensicSignal{Key="risco_tempo",Title="90% dos parecidos em idade caíram em 60 min"},
   new ForensicSignal{Key="semelhanca",Title="90% dos casos mais parecidos caíram"},
   new ForensicSignal{Key="criador",Title="Criador com 2 ou mais colapsos",Observed=true},
   new ForensicSignal{Key="familia",Title="Família de código com 2 ou mais colapsos",Observed=true},
   new ForensicSignal{Key="financiador",Title="Financiador com 2 ou mais colapsos",Observed=true},
   new ForensicSignal{Key="carteiras",Title="Mesmos compradores de um token que caiu",Observed=true},
   new ForensicSignal{Key="circular",Title="Metade do volume na ida e volta das mesmas carteiras"},
   new ForensicSignal{Key="concentrado",Title="Um grupo com metade do volume",Observed=true},
   new ForensicSignal{Key="lp_livre",Title="Metade da LP livre para sair (frente A)",Observed=true},
   new ForensicSignal{Key="bundle",Title="Bundle com 20% do token (frente B)"}};
  // These come from readings of the chain, when they exist. The limits are choices: there is no recorded history to fit them.
  static readonly Dictionary<string,Tuple<string,double>> FromBoard=new Dictionary<string,Tuple<string,double>>{{"circular",Tuple.Create("volume_mesmas_carteiras_pct",50.0)},{"concentrado",Tuple.Create("participantes_maior_pct",50.0)},{"lp_livre",Tuple.Create("lp_livre_pct",50.0)},{"bundle",Tuple.Create("bundle_pct",20.0)}};

  static bool Near(double a,double b,double by){return Math.Abs(a/b-1)<=by;}
  // A few cases say little: the rate starts from the average of all and moves as cases arrive. Ten cases weigh as much as the average.
  internal static double Shrunk(int bad,int n,double all){return 100*(bad+10*all)/(n+10);}
  static double? Middle(IEnumerable<double> v){var a=v.OrderBy(x=>x).ToArray();return a.Length==0?(double?)null:(a[(a.Length-1)/2]+a[a.Length/2])/2;}
  static int Stratum(double? age){return !age.HasValue?0:age<15?1:age<360?2:3;}

  // What the two pools had in common when each one was first seen, from 0 (equal) to 1. Null = too few known values on both sides.
  static readonly double[] Ranges={2,1.5,3,2,2,3}; // liquidity, value over liquidity, age, purchases, sales and turnover, in powers of ten
  internal static double? Distance(ForensicCase a,ForensicCase b){
   double[] x=a.Scale,y=b.Scale;double sum=0;int n=0;for(int i=0;i<x.Length;i++){double d=Math.Abs(x[i]-y[i]);if(double.IsNaN(d))continue;n++;sum+=Math.Min(1,d/Ranges[i]);}if(n<4)return null;return (sum+(a.Dex==b.Dex?0:1))/(n+1);
  }

  // moment = when the program knew all of this. No case that ended after it is read. Board = what other studies already published, null when there is nothing.
  public static ForensicView Judge(ForensicCase c,PoolSight q,CaseBook book,DateTime moment,Func<string,StudyReading> board){
   var v=new ForensicView();Action<string,string,double?,string,string> say=(source,key,value,text,limits)=>v.Readings.Add(new StudyReading{Key=key,Value=value,Text=text,State=ReadingState.Estimated,Source=source,Trust=Trust.Low,Limits=limits,Rules=Rules});Action<string,string> none=(key,why)=>v.Readings.Add(new StudyReading{Key=key,State=ReadingState.Unknown,Why=why,Rules=Rules});
   if(c.Age.HasValue)v.Alarms["idade"]=c.Age<15;
   Trades(c,q,v,say,none);Pool(c,q,v,say);
   var past=book.Past(c,moment);var known=past.Where(x=>x.Decided).ToArray();int fallen=known.Count(x=>x.End==CaseEnd.Emptied);bool enough=known.Length>=LeastCases;double all=known.Length==0?0:fallen/(double)known.Length;string few="só "+known.Length+" casos com fim conhecido; são precisos "+LeastCases;
   Launch(c,known,enough,few,v,say,none);People(c,known,v,say,none);Time(c,past,q.At,v,say,none);Alike(c,known,v,say,none);
   Origin("criador","criador",c.Creator,x=>x.Creator,0,c,past,known,all,enough,few,v,say,none);Origin("familia","familia",c.Family,x=>x.Family,Platform,c,past,known,all,enough,few,v,say,none);Origin("financiador","financiador",c.Funder,x=>x.Funder,Platform,c,past,known,all,enough,few,v,say,none);
   foreach(var b in FromBoard){var i=board==null?null:board(b.Value.Item1);if(i!=null&&i.Has&&i.Value.HasValue&&i.KnownAt<=moment)v.Alarms[b.Key]=i.Value>=b.Value.Item2;}return v;
  }

  // ---- Volume that may be artificial, and whether anybody manages to sell
  static void Trades(ForensicCase c,PoolSight q,ForensicView v,Action<string,string,double?,string,string> say,Action<string,string> none){
   const string window="janelas de 5 min da fonte, que se sobrepõem; não identifica carteiras";double? n=q.Buys+q.Sells;var signs=new List<string>();int could=0;
   if(q.Volume>=0)say(Quotes,"volume_giro_x",q.Volume/q.Liquidity,null,"volume de 5 min sobre a liquidez; "+window);else none("volume_giro_x","a fonte não informou o volume");
   if(n>=20){double side=Math.Abs(q.Buys.Value-q.Sells.Value)/n.Value;say(Quotes,"volume_lado_unico_pct",100*side,null,"diferença entre compras e vendas; "+window);v.Alarms["lado_unico"]=side>.95;}else none("volume_lado_unico_pct","menos de 20 negócios na janela");
   var tickets=c.Trail.Where(x=>x.Volume>0&&x.Buys+x.Sells>=5).Select(x=>x.Volume.Value/(x.Buys+x.Sells).Value).ToArray();if(tickets.Length>5)tickets=tickets.Skip(tickets.Length-5).ToArray();
   if(tickets.Length==5){double mean=tickets.Average(),cv=Math.Sqrt(tickets.Average(x=>(x-mean)*(x-mean)))/mean;could++;if(cv<.05)signs.Add("valor médio constante");say(Quotes,"volume_ticket_variacao_x",cv,null,"variação do valor médio por negócio em cinco leituras; "+window);}else none("volume_ticket_variacao_x","menos de cinco leituras com cinco negócios");
   var back=c.Trail.LastOrDefault(x=>(q.At-x.At).TotalSeconds>=120);if(back!=null&&q.Volume.HasValue){could++;if(q.Volume/q.Liquidity>3&&Near(q.Price.Value,back.Price,.05))signs.Add("muito volume sem mover o preço");}
   if(n>=50){could++;if(Math.Abs(q.Buys.Value-q.Sells.Value)/n<.05)signs.Add("compras e vendas iguais");}
   if(could>=2){say(Quotes,"volume_indicios_n",signs.Count,null,(signs.Count==0?"nenhum indício":string.Join(", ",signs))+"; indício não prova combinação entre carteiras; "+window);v.Alarms["volume"]=signs.Count>=2;}else none("volume_indicios_n","não há leituras para dois testes");
   if(c.Resumed||c.SellReads<c.Reads||c.Reads==0){string why=c.Resumed?"o programa ficou fechado durante o caso":"a fonte não informou as vendas em todas as leituras";none("vendas_ausentes_min",why);}
   else{say(Quotes,"vendas_ausentes_min",(q.At-(c.Sold??c.Opened)).TotalMinutes,null,"tempo sem venda nas leituras recebidas; entre elas pode ter havido uma, e a fonte não diz de quem");if(c.MostBuys>=20)v.Alarms["sem_venda"]=!c.Sold.HasValue;}
   if(c.Tax.HasValue&&c.TaxNow.HasValue)say("GoPlus","venda_taxa_mudanca_x",c.TaxNow-c.Tax,null,"pontos percentuais desde a primeira auditoria do caso; a taxa é a informada pela fonte");
  }
  // ---- Sudden changes of the liquidity
  static void Pool(ForensicCase c,PoolSight q,ForensicView v,Action<string,string,double?,string,string> say){
   say(Quotes,"liquidez_do_maior_x",q.Liquidity/c.Peak,null,"liquidez de agora sobre a maior do caso; também cai quando o preço cai");if(!(c.RootBefore>0))return;double x=c.RootLast/c.RootBefore;
   say(Quotes,"liquidez_raiz_x",x,null,"liquidez sobre a raiz do preço, contra a maior do caso: abaixo de 1 parece retirada. Só vale em pool de produto constante, e a cotação do BNB move um pouco");say(Quotes,"liquidez_saltos_n",c.Jumps,null,"mudanças de mais de 5% que o preço não explica; não lidas na cadeia");v.Alarms["liquidez"]=x<=.8;
  }
  // ---- The same launch again
  static void Launch(ForensicCase c,ForensicCase[] known,bool enough,string few,ForensicView v,Action<string,string,double?,string,string> say,Action<string,string> none){
   if(!enough){none("molde_colapsos_n",few);none("homonimos_colapsos_n",few);return;}
   var mold=known.Where(x=>x.Dex==c.Dex&&Near(x.Liquidity,c.Liquidity,.02)).ToArray();int bad=mold.Count(x=>x.End==CaseEnd.Emptied);say(Cases,"molde_colapsos_n",bad,null,"de "+mold.Length+" casos que abriram com a mesma liquidez (2%); o valor pode ser o padrão de uma plataforma");v.Alarms["molde"]=bad>=10;
   string name=c.Named;if(name==""){none("homonimos_colapsos_n","sem nome");return;}int same=known.Count(x=>x.End==CaseEnd.Emptied&&x.Named==name);say(Cases,"homonimos_colapsos_n",same,null,"mesmo nome não prova mesmo autor");v.Alarms["homonimos"]=same>=2;
  }
  // ---- The same first buyers in another token. Bots that buy everything are in many tokens, so three of them together are needed, and the count says in how many tokens
  static void People(ForensicCase c,ForensicCase[] known,ForensicView v,Action<string,string,double?,string,string> say,Action<string,string> none){
   if(c.Buyers.Length<Participants.Shared){none("carteiras_comuns_n",c.Buyers.Length==0?"os primeiros compradores não foram lidos":"menos de "+Participants.Shared+" primeiros compradores");return;}var codes=new HashSet<int>(c.Codes);var mine=new HashSet<string>(c.Buyers,StringComparer.Ordinal);Func<ForensicCase,bool> shares=x=>{int n=0;foreach(int k in x.Codes)if(codes.Contains(k))n++;return n>=Participants.Shared&&x.Buyers.Count(mine.Contains)>=Participants.Shared;};var other=known.Where(x=>x.Buyers.Length>=Participants.Shared).ToArray();
   if(other.Length==0){none("carteiras_comuns_n","nenhum caso anterior com compradores lidos");return;}var same=other.Where(x=>x.Address!=c.Address&&shares(x)).GroupBy(x=>x.Address).Select(g=>g.Last()).ToArray();int bad=same.Count(x=>x.End==CaseEnd.Emptied);
   say(Cases,"carteiras_comuns_n",same.Length,null,"tokens com "+Participants.Shared+" ou mais dos mesmos primeiros compradores, entre "+other.Length+" lidos; robôs de compra também se repetem");say(Cases,"carteiras_comuns_colapsos_n",bad,null,"quantos deles perderam a liquidez");v.Alarms["carteiras"]=bad>=1;
  }
  // ---- How many pools of that age group, still whole at this same point, fell in the next minutes
  static void Time(ForensicCase c,ForensicCase[] past,DateTime at,ForensicView v,Action<string,string,double?,string,string> say,Action<string,string> none){
   double e=c.Elapsed(at);foreach(int ahead in new[]{15,60}){
    string key="risco_tempo_"+ahead+"m_pct";int n=0,bad=0;if(Stratum(c.Age)==0||e+ahead>CaseBook.WindowMinutes){none(key,Stratum(c.Age)==0?"idade desconhecida":"passa das duas horas acompanhadas");continue;}
    foreach(var x in past){if(Stratum(x.Age)!=Stratum(c.Age))continue;double seen=(x.Healthy-x.Opened).TotalMinutes;if(x.Life.HasValue){if(x.Life<=e)continue;n++;if(x.Life<=e+ahead)bad++;}else if(seen>=e+ahead)n++;}
    if(n<LeastCases){none(key,"só "+n+" casos ainda inteiros neste ponto");continue;}say(Cases,key,100.0*bad/n,null,"de "+n+" casos do mesmo grupo de idade; quem deixou de ser visto antes fica de fora, o que pode aumentar o número");if(ahead==60)v.Alarms["risco_tempo"]=bad>=.9*n;
   }
  }
  // ---- Historical cases that began like this one. Without close ones it says nothing
  static void Alike(ForensicCase c,ForensicCase[] known,ForensicView v,Action<string,string,double?,string,string> say,Action<string,string> none){
   var near=new List<KeyValuePair<double,ForensicCase>>();foreach(var x in known){var d=Distance(c,x);if(d<=.10)near.Add(new KeyValuePair<double,ForensicCase>(d.Value,x));}
   var names=new Dictionary<string,int>();// Only the closest ones are put in order. With many equal names the first ones are not enough, and then all of them are.
   Func<int,KeyValuePair<double,ForensicCase>[]> choose=most=>{var some=near;if(near.Count>most){var d=near.Select(x=>x.Key).ToArray();Array.Sort(d);some=near.Where(x=>x.Key<=d[most-1]).ToList();}names.Clear();return some.OrderBy(x=>x.Key).ThenBy(x=>x.Value.Id,StringComparer.Ordinal).Where(x=>{string s=x.Value.Named;int n;names.TryGetValue(s,out n);names[s]=n+1;return n<SameName;}).Take(Neighbours).ToArray();};var pick=choose(200);if(pick.Length<Neighbours&&near.Count>200)pick=choose(int.MaxValue);
   if(pick.Length<LeastNeighbours){none("semelhanca_colapso_pct","só "+pick.Length+" casos parecidos; são precisos "+LeastNeighbours);return;}double pct=100.0*pick.Count(x=>x.Value.End==CaseEnd.Emptied)/pick.Length;
   say(Cases,"semelhanca_colapso_pct",pct,null,"dos "+pick.Length+" casos mais parecidos na primeira leitura; parecido não é o mesmo autor, nem a mesma causa");say(Cases,"semelhanca_distancia_x",pick.Average(x=>x.Key),null,"distância média, de 0 a 1");v.Alarms["semelhanca"]=pct>=90;
  }
  // ---- Who created, which code, who paid. most = above this many contracts it is a platform or an exchange, and it accuses nobody
  static void Origin(string alarm,string key,string id,Func<ForensicCase,string> of,int most,ForensicCase c,ForensicCase[] past,ForensicCase[] known,double all,bool enough,string few,ForensicView v,Action<string,string,double?,string,string> say,Action<string,string> none){
   if(string.IsNullOrEmpty(id)){none(key+"_colapso_pct","não conhecido");return;}var mine=past.Where(x=>of(x)==id).GroupBy(x=>x.Address).Select(g=>g.Last()).ToArray();say(Cases,key+"_vistos_n",mine.Length,null,"outros contratos vistos por este programa, não todos os que existem");
   if(most>0&&mine.Length>=most){none(key+"_colapso_pct","mais de "+most+" contratos: é uma plataforma ou serviço e não acusa ninguém");return;}if(!enough){none(key+"_colapso_pct",few);return;}
   var ended=known.Where(x=>of(x)==id&&x.Address!=c.Address).GroupBy(x=>x.Address).Select(g=>g.Last()).ToArray();int bad=ended.Count(x=>x.End==CaseEnd.Emptied);say(Cases,key+"_colapso_pct",Shrunk(bad,ended.Length,all),null,bad+" de "+ended.Length+" com fim conhecido, puxado para a média geral de "+(100*all).ToString("0",CultureInfo.InvariantCulture)+"%");v.Alarms[alarm]=bad>=2&&2*bad>=ended.Length;
   if(alarm!="criador")return;var life=Middle(ended.Where(x=>x.Life.HasValue).Select(x=>x.Life.Value));if(life.HasValue)say(Cases,"criador_vida_min",life,null,"mediana do tempo com liquidez dos tokens anteriores vistos");var times=mine.Select(x=>x.Opened).Concat(new[]{c.Opened}).OrderBy(x=>x).ToArray();if(times.Length>1)say(Cases,"criador_intervalo_min",Middle(times.Skip(1).Select((x,i)=>(x-times[i]).TotalMinutes)),null,"mediana entre a primeira vista de um token e a do seguinte");
  }
 }
}
