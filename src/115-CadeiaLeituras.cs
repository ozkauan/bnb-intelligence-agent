using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // Turns a dossier into the indicators of the shared board. Evidence, suspicion and absence never share a state: what was counted on the chain is Proven, what
 // depends on a rule of this study is Estimated, with its limit written, and what was not read has no value and says why.
 public static class ChainReadings {
  public const string Chain="BNB Chain, eventos Transfer";
  const string Heuristic="Regra do estudo, não é prova de identidade. ",Clock="Segundos estimados por 0,45 s por bloco. ";
  // The indicators that say something only when the first purchases are known.
  static readonly string[] Early={"compradores_iniciais_n","compradores_iniciais_pct","compradores_novos_n","compradores_bloco_n","bundle_grupos_n","bundle_pct","bundle_restante_pct","bundle_mesma_tx_n","bundle_valores_repetidos_n","vendas_coordenadas_n","insider_carteiras_n","insider_pct","insider_pre_lancamento_n","insider_pre_lancamento_pct","sniper_n","sniper_inicial_pct","sniper_restante_pct","sniper_pressao_x"};

  public static List<StudyReading> Of(ChainDossier d){
   var list=new List<StudyReading>();var f=d.Facts;var r=d.Report;double span=Math.Max(1,ChainCollector.EarlyBlocks),seen=f.Start==ChainStart.Unknown?0:Math.Min(1,Math.Max(0,(f.To-f.From)/span));
   Action<string,double?,ReadingState,Trust,double?,string,string> put=(key,value,state,trust,cover,limits,why)=>list.Add(value.HasValue&&!double.IsNaN(value.Value)&&!double.IsInfinity(value.Value)&&(!key.EndsWith("_pct",StringComparison.Ordinal)||value>=0&&value<=100.000001)?
    new StudyReading{Key=key,Value=value,State=state,Trust=trust,Source=Chain,Coverage=cover.HasValue?(double?)Math.Min(1,Math.Max(0,cover.Value)):null,Limits=limits,Block=f.Head,BlockAt=d.HeadAt,Rules=ChainAnalysis.Version}:Missing(key,why??"dado incompleto"));
   if(f.Creator!="")list.Add(new StudyReading{Key="criador",Text=f.Creator,State=d.CreatorSource=="GoPlus"?ReadingState.Declared:ReadingState.Proven,Trust=d.CreatorSource=="GoPlus"?Trust.Low:Trust.High,Source=d.CreatorSource=="GoPlus"?"GoPlus":"BNB Chain, "+d.CreatorSource,Block=f.Start==ChainStart.Launch?f.From:f.Head,Limits="Quem criou o contrato. A carteira pode ser de um serviço que cria para outros.",Rules=ChainAnalysis.Version});else list.Add(Missing("criador","criador não identificado"));
   if(f.Watched==null)Shares(d,put); // later visits do not read the other holders, so the concentration stays with the block in which it was read
   string gap=r==null?(d.Why==""?"leitura não concluída":d.Why):r.Missing!=null?(d.Why!=""?d.Why:r.Missing):null;
   if(gap!=null){var state=d.State==DossierState.Failed||d.State==DossierState.Retry?ReadingState.Failed:ReadingState.Unknown;foreach(var k in Early)list.Add(Missing(k,gap,state));list.Add(Funder(d));return list;}

   string opening=f.Start==ChainStart.Launch?"":"Conta a partir da abertura do pool: o que houve antes não foi visto. ",sales=f.SwapsRead?"":"Sem as trocas do pool, um depósito de liquidez pode parecer venda. ";if(f.Watched!=null&&f.SwapsRead)sales="Depois da primeira leitura, um depósito de liquidez pode parecer venda. ";
   double signed=r.EarlyTx==0?0:(double)r.SignersRead/r.EarlyTx;string funding=f.FundingRead?"":"Sem a origem do BNB, grupos ligados só por ela não aparecem. ",signer=signed<1?"Assinante lido em "+r.SignersRead+" de "+r.EarlyTx+" compras. ":"";
   string noSupply=f.Supply.HasValue?null:"oferta total não lida";
   put("compradores_iniciais_n",r.EarlyBuyers,ReadingState.Proven,Trust.High,seen,opening+"Destinos distintos das compras do primeiro minuto. "+Clock,null);
   put("compradores_iniciais_pct",r.EarlyPct,ReadingState.Proven,Trust.High,seen,opening+"Parte da oferta comprada no primeiro minuto. "+Clock,noSupply);
   put("compradores_novos_n",signed>0?(double?)r.NewWallets:null,ReadingState.Proven,Trust.Medium,signed,"Compras do primeiro minuto assinadas por carteira com até "+ChainAnalysis.NewNonce+" transações antes. Carteira nova não é prova de má-fé. "+signer,"assinantes não lidos");
   put("compradores_bloco_n",r.PeakBlockBuyers,ReadingState.Proven,Trust.High,seen,"Máximo de compradores em um só bloco. Comprar no mesmo bloco pode ser coincidência e não liga carteiras.",null);
   put("bundle_mesma_tx_n",r.MultiBuyerTx,ReadingState.Proven,Trust.High,seen,"Transações que entregaram o token a duas ou mais carteiras. Um serviço que junta ordens de estranhos também faz isso.",null);
   put("bundle_valores_repetidos_n",signed>0?(double?)r.RepeatedValues:null,ReadingState.Estimated,Trust.Low,signed,Heuristic+"Compras de três ou mais carteiras com o mesmo valor não redondo. Não junta carteiras. "+signer,"assinantes não lidos");
   var bundles=r.Groups.Where(g=>g.EarlyBuyers>1).ToArray();var groupTrust=signed<.5?Trust.Low:bundles.Any(g=>g.Confidence=="alta")||bundles.Length==0&&signed>=.95&&f.FundingRead?Trust.Medium:Trust.Low;string bundle=Heuristic+opening+signer+funding;
   // Without one signer read, "no group" would only mean that nobody looked.
   string blind=signed==0&&bundles.Length==0?"assinantes não lidos":null;Func<double?,double?> look=v=>blind==null?v:null;
   put("bundle_grupos_n",look(bundles.Length),ReadingState.Estimated,groupTrust,Math.Min(seen,signed),bundle+"Zero significa que nenhuma ligação foi encontrada, não que não exista.",blind);
   put("bundle_pct",look(r.BundlePct),ReadingState.Estimated,groupTrust,Math.Min(seen,signed),bundle+"Parte da oferta comprada pelos grupos no primeiro minuto.",blind??noSupply);
   put("bundle_restante_pct",look(r.BundleHeldPct),ReadingState.Estimated,groupTrust,Math.Min(seen,signed),bundle+"Saldo dos grupos no bloco lido.",blind??noSupply??"saldo de alguma carteira do grupo não foi lido");
   put("vendas_coordenadas_n",look(r.JointSales),ReadingState.Estimated,Trust.Low,Math.Min(seen,signed),Heuristic+"Vezes em que duas ou mais carteiras de um grupo venderam em até "+ChainAnalysis.JointBlocks+" blocos. Venda feita por contrato intermediário pode não aparecer. "+sales,blind);
   bool creator=f.Creator!="";double linked=f.Start==ChainStart.Launch?1:.5;string insider=Heuristic+opening+funding+"Só conta ligação demonstrada com o criador ou recebimento antes da primeira compra. Comprar cedo ou usar a mesma corretora não conta. "+(r.Airdrop?"O criador distribuiu o token a "+r.CreatorRecipients+" carteiras, que não foram contadas. ":"");
   var linkTrust=r.Insiders.Any(x=>x.Confidence=="alta")?Trust.Medium:Trust.Low;
   put("insider_carteiras_n",creator?(double?)r.Insiders.Count:null,ReadingState.Estimated,linkTrust,seen*linked,insider,"criador não identificado");
   put("insider_pct",r.InsiderHeldPct,ReadingState.Estimated,linkTrust,seen*linked,insider+"Saldo do criador somado ao das carteiras ligadas.",!creator?"criador não identificado":noSupply??"saldo de alguma carteira ligada não foi lido");
   bool launch=f.Start==ChainStart.Launch;string unseen=launch?"criador não identificado":"a criação do token não foi vista";var signedBy=d.CreatorSource=="GoPlus"?ReadingState.Estimated:ReadingState.Proven;put("insider_pre_lancamento_n",launch&&creator?(double?)r.PrelaunchWallets:null,signedBy,Trust.High,seen,"Carteiras que receberam o token antes da primeira compra, sem contar o criador.",unseen);put("insider_pre_lancamento_pct",launch&&creator?r.PrelaunchPct:null,signedBy,Trust.High,seen,"Parte da oferta recebida antes da primeira compra, sem contar o criador.",launch&&creator?noSupply:unseen);
   string sniper=Heuristic+opening+Clock+"Quem comprou nos primeiros "+ChainAnalysis.SniperSeconds+" segundos, sem contar o criador. ";
   put("sniper_n",r.Snipers,ReadingState.Estimated,Trust.Medium,seen,sniper,null);put("sniper_inicial_pct",r.SniperPct,ReadingState.Estimated,Trust.Medium,seen,sniper,noSupply);put("sniper_restante_pct",r.SniperHeldPct,ReadingState.Estimated,Trust.Medium,seen,sniper+"Do que compraram, o que ainda têm.",noSupply??"saldo de algum comprador não foi lido");
   double? press=r.SniperHeldPct.HasValue&&f.InPool>0&&f.Supply>0?r.SniperHeldPct*f.Supply/100/f.InPool:null;put("sniper_pressao_x",press,ReadingState.Estimated,Trust.Low,seen,sniper+"Saldo deles dividido pelos tokens do pool. 1 significa vender o mesmo tanto que o pool tem. Não prevê venda.","saldo do pool ou dos compradores não lido");
   list.Add(Funder(d));return list;
  }
  static StudyReading Missing(string key,string why,ReadingState state=ReadingState.Unknown){return new StudyReading{Key=key,State=state,Why=why,Source=Chain,Rules=ChainAnalysis.Version};}
  static StudyReading Funder(ChainDossier d){
   var f=d.Facts;if(!f.FundingRead)return Missing("financiador",d.FundingWhy??"não consultado",ReadingState.NotAsked);var mine=f.Funding.Where(x=>MultiEvidence.AddressEquals(x.Wallet,f.Creator)).OrderByDescending(x=>x.Block).FirstOrDefault();if(mine==null)return Missing("financiador","nenhum BNB recebido pelo criador nas 12 horas anteriores");
   var kind=ChainPlaces.Of(mine.Funder,f);return new StudyReading{Key="financiador",Text=mine.Funder,State=ReadingState.Declared,Trust=ChainPlaces.People(kind)?Trust.Medium:Trust.Low,Source="NodeReal, transferências de BNB",Block=mine.Block,Limits=(ChainPlaces.People(kind)?"":"É um serviço, que atende muita gente. ")+"Último BNB recebido pelo criador antes do lançamento, até 12 horas.",Rules=ChainAnalysis.Version};
  }
  static void Shares(ChainDossier d,Action<string,double?,ReadingState,Trust,double?,string,string> put){
   var f=d.Facts;bool whole=d.Report!=null&&d.Report.Shares!=null&&d.Report.Shares.Whole&&d.Report.Shares.Listed>0&&f.To>=f.From;var s=whole?d.Report.Shares:d.Listed;
   string why=f.BadLedger?"os saldos do contrato não seguem as transferências":"menos de cinco carteiras na lista da fonte";if(s==null||s.Listed==0){foreach(var k in new[]{"concentracao_real_pct","concentracao_grupos_pct","concentracao_contratos_pct","concentracao_queima_pct"})put(k,null,ReadingState.Unknown,Trust.None,null,null,f.BadLedger?why:"lista de holders indisponível");return;}
   string from=whole?"Saldos refeitos com todas as transferências até o bloco "+Math.Max(f.To,f.LaterAll?f.BalancesAt:0)+". ":"Lista dos maiores holders da GoPlus, com saldo lido na cadeia. "+Fmt.Pct(s.Unknown,0)+" da oferta fica fora da lista. ",kinds=s.Unclassified>0?"Inclui "+Fmt.Pct(s.Unclassified)+" em endereços ainda não classificados. ":"";
   put("concentracao_real_pct",s.TopWallets,ReadingState.Estimated,whole?Trust.Medium:Trust.Low,whole?1:s.Total/100,from+"Dez maiores carteiras, sem pool, queima, contratos, bloqueadores, roteadores e corretoras conhecidas. "+(s.Most.HasValue?"Valor mínimo, com "+s.People+" carteiras na lista. O máximo possível é "+Fmt.Pct(s.Most)+". ":"")+kinds,why);
   put("concentracao_grupos_pct",whole?s.TopEntities:null,ReadingState.Estimated,Trust.Low,1,from+"Dez maiores donos, com cada grupo contado como um. "+Heuristic,"sem as transferências do início, os grupos não são conhecidos");
   put("concentracao_contratos_pct",whole||s.Total>0?(double?)Math.Min(100,s.Contract):null,ReadingState.Estimated,whole?Trust.Medium:Trust.Low,whole?1:s.Total/100,from+"Contratos que não são pool, bloqueador, roteador nem plataforma conhecida.",null);
   put("concentracao_queima_pct",Math.Min(100,s.Burn),ReadingState.Estimated,whole?Trust.High:Trust.Medium,whole?1:s.Total/100,from+"Tokens em endereços de queima.",null);
  }

  // What the memory knew at that moment about who created the token, who paid and who bought first.
  public static List<StudyReading> Past(AddressMemory memory,string token,string creator,IEnumerable<string> snipers,string funder,DateTime moment){
   var list=new List<StudyReading>();string since="Só conhece o que este programa viu desde "+memory.Since.ToLocalTime().ToString("dd/MM/yyyy",CultureInfo.InvariantCulture)+". ";
   Action<string,double,string,double?> put=(key,v,limits,cover)=>list.Add(new StudyReading{Key=key,Value=v,State=ReadingState.Estimated,Trust=Trust.Low,Source="Memória de endereços do programa",Limits=since+limits,Coverage=cover,Rules=ChainAnalysis.Version});
   string[] names={"criador_tokens_n","criador_colapsos_n","criador_abandonos_n","criador_esvaziados_n"};string why=!PublicApi.IsAddress(creator)?"criador não identificado":AddressBook.KindOf(creator)!=AddressKind.Unknown?"o criador informado é um serviço":null;var other=why==null?memory.Tokens(creator,AddressRole.Creator,moment,token):new string[0];
   if(other.Length>=AddressMemory.ManyTokens)why="o endereço criou "+other.Length+" tokens: provável fábrica ou serviço";
   if(why!=null)foreach(var n in names)list.Add(new StudyReading{Key=n,State=ReadingState.Unknown,Why=why,Source="Memória de endereços do programa",Rules=ChainAnalysis.Version});
   else{var fates=other.Select(c=>memory.FateOf(c,moment)).ToArray();int known=fates.Count(x=>x!=TokenFate.Unknown);double? cover=other.Length==0?(double?)null:(double)known/other.Length;
    put(names[0],other.Length,"Outros tokens do mesmo criador. Zero não prova que seja o primeiro.",null);
    Action<string,TokenFate[],string> fate=(key,which,text)=>{if(other.Length>0&&known==0)list.Add(new StudyReading{Key=key,State=ReadingState.Unknown,Why="desfecho desconhecido dos "+other.Length+" tokens anteriores",Source="Memória de endereços do programa",Rules=ChainAnalysis.Version});else put(key,fates.Count(x=>which.Contains(x)),text+" Desfecho conhecido em "+known+" de "+other.Length+".",cover);};
    // What only the source declared is another indicator. While there is no proof for those tokens, zero collapses would be a false comfort.
    int gone=fates.Count(x=>x==TokenFate.Drained);if(gone>0&&!fates.Contains(TokenFate.Collapsed))list.Add(new StudyReading{Key=names[1],State=ReadingState.Unknown,Why=gone+" token(s) sem liquidez segundo a fonte, sem confirmação de dois operadores",Source="Memória de endereços do programa",Rules=ChainAnalysis.Version});
    else fate(names[1],new[]{TokenFate.Collapsed},"Tokens anteriores com colapso de liquidez confirmado por dois operadores. Não diz quem a retirou."+(gone>0?" Outros "+gone+" só segundo a fonte.":""));
    fate(names[2],new[]{TokenFate.Abandoned},"Tokens anteriores que ficaram 30 minutos sem negócios.");fate(names[3],new[]{TokenFate.Drained},"Tokens anteriores sem liquidez em três leituras da DEX Screener. Só a fonte diz, a cadeia não confirmou.");}
   if(PublicApi.IsAddress(funder)&&AddressBook.KindOf(funder)==AddressKind.Unknown){int n=memory.Tokens(funder,AddressRole.Funder,moment,token).Length;if(n<AddressMemory.ManyTokens)put("financiador_tokens_n",n,"Outros tokens cujo criador recebeu BNB do mesmo endereço.",null);else list.Add(new StudyReading{Key="financiador_tokens_n",State=ReadingState.Unknown,Why="o endereço atende muitos criadores: provável serviço",Source="Memória de endereços do programa",Rules=ChainAnalysis.Version});}
   else list.Add(new StudyReading{Key="financiador_tokens_n",State=ReadingState.Unknown,Why=PublicApi.IsAddress(funder)?"o financiador é um serviço conhecido":"financiador desconhecido",Source="Memória de endereços do programa",Rules=ChainAnalysis.Version});
   if(snipers!=null)put("sniper_recorrentes_n",snipers.Count(a=>{int n=memory.Tokens(a,AddressRole.Sniper,moment,token).Length;return n>=2&&n<AddressMemory.ManyTokens;}),"Compradores dos primeiros segundos que também foram os primeiros em pelo menos outros dois tokens. Indica automação, não má-fé.",null);
   return list;
  }

  // What the linked wallets did after the position was opened. Only for open positions.
  public static List<StudyReading> SinceEntry(ChainDossier d,DateTime entry){
   var f=d.Facts;var list=new List<StudyReading>();Func<string,string,StudyReading> none=(k,w)=>Missing(k,w);if(d.Report==null||!d.HeadAt.HasValue||f.Supply==null||f.Start==ChainStart.Unknown||(entry-d.At).TotalMinutes>1){string w=(entry-d.At).TotalMinutes>1?"o relógio do computador voltou para antes da entrada":d.Why==""?"carteiras ligadas desconhecidas":d.Why;list.Add(none("ligadas_saida_pct",w));list.Add(none("ligadas_vendas_n",w));return list;}
   var who=new HashSet<string>(d.Report.Insiders.Select(x=>x.Address).Concat(d.Report.Groups.SelectMany(g=>g.Members)),StringComparer.OrdinalIgnoreCase);if(f.Creator!="")who.Add(f.Creator);who.RemoveWhere(a=>!ChainPlaces.People(ChainPlaces.Of(a,f)));
   // HeadAt and entry are compared by the distance to now. The block of the entry is estimated, with a small margin to avoid counting what came before it.
   long since=f.Head-(long)Math.Max(0,((d.At-entry).TotalSeconds)/ChainAnalysis.BlockSeconds);var rows=f.Moves.Concat(f.Later).Where(m=>m.Block>since&&who.Contains(m.From)&&!who.Contains(m.To)).GroupBy(m=>m.Tx+"|"+m.Index).Select(g=>g.First()).ToArray();
   int unseen=who.Count(a=>!d.Watch.Contains(a,StringComparer.OrdinalIgnoreCase));double cover=who.Count==0?1:1-(double)unseen/who.Count;string limits=Heuristic+"Carteiras ligadas ao criador ou a um grupo: "+who.Count+". Contado desde a entrada, com o bloco dela estimado. ";
   list.Add(new StudyReading{Key="ligadas_saida_pct",Value=Math.Min(100,100*rows.Sum(m=>m.Amount)/f.Supply.Value),State=ReadingState.Estimated,Trust=Trust.Low,Source=Chain,Block=f.Head,BlockAt=d.HeadAt,Coverage=cover,Limits=limits+"Parte da oferta que saiu delas para fora do grupo.",Rules=ChainAnalysis.Version});
   list.Add(new StudyReading{Key="ligadas_vendas_n",Value=rows.Where(m=>ChainPlaces.Of(m.To,f)==Party.Pool||ChainPlaces.Of(m.To,f)==Party.Launchpad).Select(m=>m.Tx).Distinct().Count(),State=ReadingState.Estimated,Trust=Trust.Low,Source=Chain,Block=f.Head,BlockAt=d.HeadAt,Coverage=cover,Limits=limits+"Transações delas com destino ao pool. Pode incluir depósito de liquidez.",Rules=ChainAnalysis.Version});
   return list;
  }
 }
}
