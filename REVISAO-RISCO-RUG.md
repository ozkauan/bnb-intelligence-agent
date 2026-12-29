# Prevenção de rug pulls: liquidez, vendas reais e alerta de colapso

Rodada P0, Frente A. Atualizado em 28/12/2026. Situação: **em revisão, não publicado**. Tudo é estudo: nada aqui compra, vende, bloqueia ou muda um preço, e tudo que consulta a rede vem **desligado**.

Base: contratos compartilhados da rodada (PR 29), sobre a build 526. O código de decisão não mudou (hash `e40193a7311eaaef`), então a coorte e as 72 horas continuam.

## O que o programa passa a saber fazer

| Parte | Arquivo | O que responde |
|---|---|---|
| Trocas reais | `src/101-TrocasCadeia.cs` | Compra ou venda, valor e quem enviou, lidos do evento `Swap` do pool certo (V2, Uniswap V3 e PancakeSwap V3) |
| Liquidez | `src/102-LiquidezCadeia.cs` | Quanto da LP está queimado, bloqueado, em carteiras, em contrato desconhecido ou sem dono encontrado; maior dono, criador, vencimento, adições e retiradas |
| Vendas efetivas | `src/103-VendasEfetivas.cs` | Vendas, vendedores distintos, valor, frequência, tempo desde a última, concentração, ida e volta e transferências que não são venda |
| Vigia de colapso | `src/104-VigiaLiquidez.cs` | Suspeita, confirmação por dois operadores, tempos e se ainda haveria saída no bloco lido |
| Classe de risco | `src/105-ClassificacaoRug.cs` | Evidências, suspeitas e ausências, em listas separadas |
| Ligação ao programa | `src/106-EstudoRisco.cs` | Fila, limites, disco, relatório e resumo do diagnóstico |

As leituras aparecem em **Investigador › Risco e cadeia**, e o resumo em **Laboratório › Segurança e dados**.

## Como ligar

Em **Configurações**, ligue "Acesso experimental à BNB Chain" (Frente C) e depois "Auditoria da liquidez", "Vendas efetivas" e "Alerta de colapso de liquidez". Cada uma é independente. Sem o acesso, os estudos registram "não consultado". Para desligar, basta voltar a opção: nada do agente depende delas.

## O que era visível antes da queda

Caso de referência: um token novo em que a liquidez foi retirada com o preço ainda parado na fonte. Os dados foram separados pelo momento em que o programa os conheceu.

**Conhecido antes:** pool com minutos de vida; muitas compras e nenhuma venda; a GoPlus sem lista de donos da LP e com contagem de holders atrasada; outros contratos com o mesmo nome e liquidez inicial parecida que já tinham colapsado.

**Só conhecido depois:** a liquidez quase zerada. O primeiro sinal foi uma cotação do Shadow que o motor recusou por ordem incerta, com o preço igual ao anterior. Nesse momento a liquidez que restava já não pagava a posição. **Não ficou demonstrado que uma detecção mais rápida permitiria vender.**

Ninguém leu, antes da compra, quem controlava a LP. É essa a lacuna que a auditoria cobre.

## Hipóteses

Medidas em 7.470 pools e 410 mil cotações de sessões das builds 521 a 526, analisadas fora do repositório. Colapso: a liquidez caiu para 10% ou menos do pico, com pico de US$ 5 mil ou mais. Foram 2.013.

| Hipótese | Resultado | Evidência | Limite |
|---|---|---|---|
| O colapso é retirada de LP, e não uma venda grande | **Confirmada** | Em 1.819 de 2.012 casos (90%) o produto das reservas, estimado pela fonte, caiu mais de 90%. Venda não faz isso | Estimado por preço e liquidez da fonte, não lido na cadeia |
| Uma retirada parcial avisa antes do colapso | **Refutada**, nas cotações | Só 6 de 2.012 tiveram queda anterior de 5% ou mais. Em 2.000 de 2.013, a leitura imediatamente anterior ainda estava em 70% do pico ou mais | Intervalo mediano de 31 s entre leituras; algo mais curto não aparece |
| O preço pode parecer parado enquanto a liquidez some | **Confirmada** | 151 colapsos (7,5%) com preço dentro de 15% do anterior | Pode ser só atraso da fonte |
| Zero vendas indica rug pull | **Inconclusiva** | Aos 5 minutos, com 5 compras ou mais: 95% de colapso em uma hora sem vendas e 88% com vendas. Aos 30 minutos: cerca de 48% e 22% | Muitos casos sem desfecho observado, nomes repetidos que não são independentes e amostra pequena nos mais velhos. Tokens legítimos também passam minutos sem venda. **Não vira bloqueio** |
| LP bloqueada ou queimada reduz o colapso | **Inconclusiva** | Pela GoPlus: com 99% ou mais, 0 colapsos em 6; com 0%, 300 em 332; sem informação, 1.108 em 1.167 | Seis casos não provam nada, e a idade do pool explica parte |
| O dado ausente da GoPlus é sinal de segurança | **Refutada** | Sem informação de LP, 95% colapsaram | Pools muito novos |
| Cotação recusada pelo motor pode trazer o primeiro sinal | **Confirmada em poucos casos** | O vigia, repetido sobre 555 mil cotações, achou 8 suspeitas em cotações recusadas: 6 se confirmaram e 2 voltaram. A cotação aceita chegou depois de 29 s, na mediana | Oito casos |
| Avisar antes permitiria vender | **Inconclusiva** | No caso de referência, não havia mais liquidez no primeiro aviso | O vigia passa a medir isso em cada caso |
| O vigia gera poucos falsos alertas | **Confirmada nas cotações antigas** | 1.910 suspeitas, 55 (2,9%) com a liquidez de volta em 10 minutos | Sem a confirmação na cadeia, que não existia nesses dados |

**Consequência:** nas cotações, o aviso chega junto com a queda. O que pode ser conhecido antes é quem controla a LP.

## Como cada parte decide

**Liquidez.** Os saldos de LP saem dos eventos do próprio token de LP e os maiores são conferidos no mesmo bloco. Se a soma não fecha com o total, o que falta aparece como "sem dono". Contrato que ninguém identificou não conta como livre nem como bloqueado. Um bloqueio só conta como bloqueado com o registro do bloqueador e a data futura; com saldo em bloqueador conhecido e sem data, a leitura diz "vencimento não verificado". Bloqueio vencido volta a ser livre. O que a GoPlus declara fica em outra leitura (`lp_bloqueada_declarada_pct`) e a divergência aparece.

- **V2:** donos do token de LP. Bloqueadores: PinkLock v1 (só saldo), PinkLock v2 e UNCX para PancakeSwap V2 (saldo e datas).
- **V3:** donos das posições na faixa do preço atual. A soma é comparada com a liquidez ativa do pool.
- **V4, Infinity e curva de lançamento:** sem leitura, com o motivo escrito.

**Vendas.** Só o evento `Swap` do pool conta. Mover tokens para o pool sem troca é contado à parte. O vendedor é quem enviou a transação, nunca o roteador. Sem a carteira, "vendedores distintos" fica desconhecido.

**Vigia.** Ouve todas as cotações, inclusive as recusadas, sem consultar nada. Suspeitas: liquidez a 10% ou menos da referência; queda à metade com retirada; duas fontes que divergem; pool de posição aberta que some da fonte por 45 segundos enquanto ela responde por outros. Uma cotação recusada pode levantar suspeita e nunca vira referência. A confirmação usa dois operadores. Se eles discordam, o resultado é inconclusivo. Nó atrasado mais de 15 segundos não confirma nem nega.

**Tempos medidos:** da retirada (evento na cadeia) à suspeita, da suspeita à primeira leitura, à confirmação e à saída do motor. Também a liquidez na cadeia e se uma venda ainda receberia algo **no bloco lido**, o que não garante a execução. As durações usam um contador que não depende do relógio do Windows. Depois de reabrir o programa, um caso continua, com os tempos desconhecidos.

**Classe.** "Colapso confirmado", "liquidez pode ser retirada", "suspeito", "sem sinal conhecido" ou "dados insuficientes". Só leitura na cadeia é evidência. Número de API ou estimativa é suspeita. Nenhuma classe diz que um token é seguro.

## Limites

1. **Nunca rodou contra a rede real.** O ambiente de desenvolvimento bloqueia os nós. Foi testado com cadeia simulada e, fora do PR, com o acesso da Frente C respondido por nós simulados.
2. Os nós sem chave guardam cerca de 70 minutos de eventos. Em pool mais velho, o histórico é parcial e a leitura diz isso.
3. A cota é curta. Pools sem posição têm no máximo 12 confirmações por hora; os outros ficam "sem confirmação", que não é falso alerta.
4. Bloqueadores fora da lista aparecem como contrato não identificado. Os formatos de registro vieram de cópias públicas do código; um registro que não faz sentido ou não cabe no saldo é ignorado.
5. Várias carteiras podem ser da mesma pessoa. Isso é tema da Frente B.
6. O valor em dólar das vendas usa o BNB no momento da leitura.
7. Em V3, o valor de saída depois do colapso fica desconhecido.
8. O imposto de venda do token não entra na conta da saída.

## Custos medidos

Teste `p0 rug recursos`, em Mono: uma hora simulada, 40 cotações por segundo e uma posição aberta.

| Medida | Resultado |
|---|---|
| Ouvir uma cotação | 0,005 ms |
| Passada de um segundo na tela | 0,4 ms em média, 5 ms no pior caso |
| Memória | 4,2 MB com 1.200 pools |
| Disco (`estudos-cadeia/risco`) | 3 KB; limite de 20 MB no código |
| Perguntas à cadeia | 98 por hora, em 47 pedidos |
| Código | 87 KB |

Uma confirmação em V2 custa 1 ou 2 perguntas por operador, porque o que nunca muda no pool de uma posição é lido antes.

## Testes

`tests/RiscoRug*.cs`, 13 grupos, com valores fictícios. Cobrem: preço parado com liquidez sumindo; token sem vendas no início; LP parcialmente bloqueada, vencida, em parcelas, sem data e sem dono; liquidez concentrada; retirada parcial e total; falha da rede em cada passo; nó atrasado; operadores que discordam; fonte fora do ar; relógio que pula; reinício com caso aberto; arquivo cortado; horas fechado; falta de cota; limites de 20 perguntas, 128 blocos de estado e 9.500 de eventos; e custo.

| Verificação | Resultado |
|---|---|
| Grupos `p0`, em Mono | 1.145 verificações, 0 falhas |
| Suíte dividida em 13 partes, em Mono | 0 grupos com falha. MP4 e vídeo com som só são verificados no Windows |
| `--decisoes` contra a 526 | 84.076 linhas idênticas |
| Hash de `decisao` e de `validacao` | Iguais aos da 526 |
| `Agent.cs` com os contratos e esta frente | 1.714.439 bytes, de 2.097.152 aceitos |
| Ensaio com o acesso real da Frente C e nós simulados | V2 e V3 completos em 21 s; colapso confirmado por dois operadores. Achou e corrigiu um defeito: pedido só de recibos vem sem bloco |
| Windows, commit `ee09524` | 299.653 verificações, 0 grupos com falha. O código desta frente não mudou depois; o commit final é verificado no PR |

## Para voltar atrás

Desligue as opções. Para remover, reverta o PR: os arquivos ficam só em `estudos-cadeia/risco`, separados das carteiras, e podem ser apagados.
