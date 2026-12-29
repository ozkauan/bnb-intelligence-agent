# Prevenção de rug pulls: liquidez, vendas reais e alerta de colapso

Rodada P0, Frente A. Atualizado em 29/12/2026, com as correções da revisão independente. Situação: **publicado na 527, desligado**. Tudo é estudo: nada aqui compra, vende, bloqueia ou muda um preço, e tudo que consulta a rede vem **desligado**.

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
| O colapso é retirada de LP, e não uma venda grande | **Inconclusiva**: inferida, não comprovada | Em 1.819 de 2.012 casos (90%) o produto das reservas, estimado pelo preço e pela liquidez da fonte, caiu mais de 90%. Uma venda não faria isso, se os dois números da fonte forem do mesmo instante | Nenhum desses casos teve o evento de retirada lido na cadeia. Fonte atrasada ou inconsistente pode produzir o mesmo número. O estudo agora procura o evento em cada caso novo |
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

Zero vendas tem três respostas diferentes: **nenhuma venda no período completo** (zero, lido na cadeia), **nenhuma venda na parte lida** (sem número, com o motivo) e **impossível verificar**. O período é parcial quando faltam blocos no fim, quando houve uma pausa sem leitura ou quando uma troca não pôde ser lida. Nesse caso, as vendas encontradas são um mínimo, a confiança é baixa e a classe de risco não usa a ausência de venda. Um bloco faltando já torna a leitura parcial. Até 40 blocos de atraso (18 segundos), comuns no nó dos eventos, a leitura só espera a próxima rodada em vez de repetir a consulta: isso é atualidade, e não cobertura. A mesma regra vale para "nenhuma retirada de LP".

**Vigia.** Ouve todas as cotações, inclusive as recusadas, sem consultar nada. Suspeitas: liquidez a 10% ou menos da referência; queda à metade com retirada; duas fontes que divergem; pool de posição aberta que some da fonte por 45 segundos enquanto ela responde por outros. Uma cotação recusada pode levantar suspeita e nunca vira referência. A resposta de um operador é só evidência. O resultado só é confirmado ou negado quando dois operadores diferentes concordam.

| Situação | O que o quadro mostra |
|---|---|
| Suspeita | Sem valor, em verificação |
| Um operador | Queda vista por um operador, provisória, confiança baixa |
| Dois concordam | Colapso confirmado, queda forte confirmada ou negado pela cadeia |
| Discordam | Operadores discordam. A causa e a saída possível são desfeitas; a hora da primeira evidência continua registrada |
| O segundo não responde | Confirmação incompleta. Ele é perguntado de novo depois de 2, 5 e 10 minutos |
| Ninguém responde | Impossível verificar |

Não confirmam nem negam: nó atrasado mais de 15 segundos, bloco com horário no futuro, bloco sem idade conhecida, o mesmo operador respondendo duas vezes, um segundo operador que ainda não chegou ao bloco do primeiro e, para negar, um bloco anterior ao alerta.

**Causa.** Reservas e preço só sugerem uma retirada: "inferida pelas reservas". Ela passa a "comprovada por evento" quando os eventos `Burn` do pool, nos cinco minutos anteriores, explicam pelo menos metade do que sumiu. Os eventos vêm de um operador só.

**Tempos medidos:** da retirada (evento na cadeia) à suspeita, da suspeita à primeira evidência (um operador), à confirmação (dois) e à saída do motor. A hora da primeira evidência e a da confirmação ficam em campos separados. Também a liquidez na cadeia e se uma venda ainda receberia algo **no bloco lido**, o que não garante a execução. As durações usam um contador que não depende do relógio do Windows. Depois de reabrir o programa, um caso continua, com os tempos desconhecidos.

**Classe.** "Colapso confirmado" (só com dois operadores), "liquidez pode ser retirada", "suspeito", "sem sinal conhecido" ou "dados insuficientes". Só leitura na cadeia é evidência. Número de API ou estimativa é suspeita. Nenhuma classe diz que um token é seguro.

## Correções da revisão independente (29/12/2026)

| Apontamento | Resultado | Causa | Correção | Teste |
|---|---|---|---|---|
| Um operador já virava "colapso confirmado", com confiança alta na classe | **Confirmado** | O veredito era escrito na primeira resposta, e a segunda só o rebaixava depois | Estados separados, campo `Operators` e classe que exige dois | `p0 rug confirmacao`, `p0 rug operadores`, `p0 rug classes` |
| Sem distinção entre a primeira evidência e a confirmação | **Confirmado** | Havia um só tempo, o da primeira resposta | Duas horas e duas durações, gravadas e mantidas ao reabrir | `p0 rug confirmacao`, `p0 rug operadores` |
| `saida_possivel` continuava depois da discordância | **Confirmado** | A leitura publicada na primeira resposta nunca era desfeita | Só é publicada com dois operadores, e fica a pior das duas contas, com o operador, o bloco e a hora dela | `p0 rug operadores` |
| Segundo indisponível deixava "colapso confirmado" | **Confirmado** | O caso encerrava com o veredito do primeiro | "Confirmação incompleta", com novas tentativas | `p0 rug operadores` |
| Fechar entre as respostas mantinha a conclusão de um | **Confirmado** | O arquivo guardava o veredito do primeiro | Ao reabrir, só o segundo é perguntado. Conclusão gravada sem dois operadores não vale | `p0 rug operadores` |
| `vendas_reais_n` igual a zero com janela incompleta | **Confirmado** | A leitura era sempre `Proven`, e a classe não olhava a cobertura | Três respostas para zero vendas; cobertura mede atraso, pausa e troca ilegível | `p0 rug vendas cobertura` |
| Trocas ilegíveis eram ignoradas em silêncio | **Confirmado** | O leitor descartava o evento sem contar | Contadas em `SwapBatch.Illegible` | `p0 rug vendas cobertura` |
| Horário futuro ou desconhecido do bloco era aceito | **Confirmado** | Só o atraso acima de 15 s era conferido | Idade conhecida e no máximo 5 s à frente, também para ler vencimento de LP | `p0 rug confirmacao` |
| Relógio local errado muda os tempos medidos | **Refutado** para as durações | Elas usam um contador próprio | Nenhuma. Sem referência de rede, a hora do evento agora fica desconhecida | `p0 rug reinicio`, `p0 rug confirmacao` |
| Os 90% de 2.012 casos provam retirada de LP | **Refutado** | É uma conta sobre preço e liquidez da fonte | Hipótese reclassificada, e causa inferida separada da comprovada | `p0 rug confirmacao` |

Mais dois defeitos encontrados na conferência: uma queda à metade recebia a classe "colapso confirmado", e uma leitura de vendas interrompida não era retomada logo. Os dois foram corrigidos.

A rede de cada nó (`eth_chainId`) é conferida no acesso da Frente C. Aqui, os nós só são comparados pelo endereço: dois endereços da mesma empresa pareceriam dois operadores, e a lista da Frente C evita isso.

## Limites

1. **Nunca rodou contra a rede real.** O ambiente de desenvolvimento bloqueia os nós. Foi testado com cadeia simulada e, fora do PR, com o acesso da Frente C respondido por nós simulados.
2. Os nós sem chave guardam cerca de 70 minutos de eventos. Em pool mais velho, o histórico é parcial e a leitura diz isso.
3. A cota é curta. Pools sem posição têm no máximo 12 confirmações por hora; os outros ficam "impossível verificar", que não é falso alerta.
4. Bloqueadores fora da lista aparecem como contrato não identificado. Os formatos de registro vieram de cópias públicas do código; um registro que não faz sentido ou não cabe no saldo é ignorado.
5. Várias carteiras podem ser da mesma pessoa. Isso é tema da Frente B.
6. O valor em dólar das vendas usa o BNB no momento da leitura.
7. Em V3, o valor de saída depois do colapso fica desconhecido.
8. As duas leituras podem ser de blocos diferentes. Se a liquidez voltar entre elas, o resultado é "operadores discordam".
9. O imposto de venda do token não entra na conta da saída.

## Custos medidos

Teste `p0 rug recursos`, em Mono: uma hora simulada, 40 cotações por segundo e uma posição aberta.

| Medida | Resultado |
|---|---|
| Ouvir uma cotação | 0,005 ms |
| Passada de um segundo na tela | 0,4 ms em média, 5 ms no pior caso |
| Memória | 4,2 MB com 1.200 pools |
| Disco (`estudos-cadeia/risco`) | 3 KB; limite de 20 MB no código |
| Perguntas à cadeia | 98 por hora, em 47 pedidos |
| Código | 101 KB, acima dos 90 KB previstos no contrato por causa das correções |

Uma confirmação em V2 custa 1 ou 2 perguntas por operador, porque o que nunca muda no pool de uma posição é lido antes.

## Testes

`tests/RiscoRug*.cs`, 15 grupos, com valores fictícios. Cobrem: preço parado com liquidez sumindo; token sem vendas no início; LP parcialmente bloqueada, vencida, em parcelas, sem data e sem dono; liquidez concentrada; retirada parcial e total; falha da rede em cada passo; nó atrasado; primeiro ou segundo operador errado, segundo ausente, segundo que volta depois, mesmo operador duas vezes, reinício entre as respostas e recuperação da liquidez; zero vendas com leitura completa, interrompida, com pausa e com troca ilegível; bloco do futuro ou sem idade; fonte fora do ar; relógio que pula; reinício com caso aberto; arquivo cortado; horas fechado; falta de cota; limites de 20 perguntas, 128 blocos de estado e 9.500 de eventos; e custo.

| Verificação | Resultado |
|---|---|
| Grupos `p0`, em Mono | 1.578 verificações, 0 falhas |
| Suíte dividida em 13 partes, em Mono | 0 grupos com falha. MP4 e vídeo com som só são verificados no Windows |
| `--decisoes` contra a 526 | 84.076 linhas idênticas |
| Hash de `decisao` e de `validacao` | Iguais aos da 526 |
| `Agent.cs` com os contratos e esta frente | 1.728.771 bytes, de 2.097.152 aceitos. A correção custou 14 mil |
| Ensaio com o acesso real da Frente C e nós simulados | V2 e V3 completos em 21 s; colapso confirmado por dois operadores. Achou e corrigiu um defeito: pedido só de recibos vem sem bloco |
| Windows, antes das correções (`f7cd2b0`) | 299.656 verificações, 0 grupos com falha. O commit final das correções é verificado no PR |

## Para voltar atrás

Desligue as opções. Para remover, reverta o PR: os arquivos ficam só em `estudos-cadeia/risco`, separados das carteiras, e podem ser apagados.
