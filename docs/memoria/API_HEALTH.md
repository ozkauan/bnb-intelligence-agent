# Fontes de dados

Atualizado em 02/01/2027. Limites e preços mudam: confira a página oficial antes de decidir. Preços e links de cada fonte estão no [ROADMAP](../../ROADMAP.md#fontes-de-dados-e-custo).

## Em uso

| Fonte | Para quê | Chave | Se falhar |
|---|---|---|---|
| DEX Screener | Preço, liquidez, volume, compras e vendas | Não | Sem compra e sem avaliação da posição |
| GeckoTerminal | Candles, descoberta e segunda cotação | Não | Sem entrada |
| GoPlus | Segurança, impostos e holders | Não | Sem entrada. A saída usa o último imposto conhecido |
| Honeypot.is | Simulação de venda e segunda leitura | Não | Usa só a GoPlus |
| RPC PublicNode | Contrato, holders e transferências | Não | Sem entrada |
| Nós públicos da BNB Chain e NodeReal | Reserva e segunda prova de pool vazio | Não | A perda não é confirmada |
| Cointelegraph RSS | Notícias | Não | Sem efeito nas regras |
| `rpc-bsc.48.club`, `rpc-bsc.blockmachine.io` e `bsc.api.pocket.network` | Estudos da rodada P0, **desligados** | Não | Só os estudos param. Nunca testados na rede real |
| GoPlus e Honeypot.is nas redes novas | Auditoria de Solana e Ethereum (P2), **desligada** | Não | Sem compra na rede. A Honeypot.is é opcional |
| DEX Screener, estudo `depois_da_venda` (P2) | Preço na BNB depois da venda ou da recusa, até 12 pedidos por minuto pela cota dos estudos | Não | O horizonte fica sem resposta. O motor não é afetado |
| `api.mainnet-beta.solana.com` | Observação (P1) e operação simulada (P2) da Solana, **desligadas** | Não | `solana-rpc.publicnode.com` assume, depois `public.rpc.solanavibestation.com`. Sem nenhum por um minuto, a rede para de comprar |
| `ethereum-rpc.publicnode.com` | Observação (P1) e operação simulada (P2) da Ethereum, **desligadas** | Não | `eth.drpc.org` assume, depois `rpc.flashbots.net`. Sem nenhum por um minuto, a rede para de comprar |
| `data-api.binance.vision` e `olinda.bcb.gov.br` | Moeda do cartão de PnL, só com BNB, SOL, ETH ou R$ escolhido: na escolha e em cada abertura do editor. Fora do limitador do motor | Não | O cartão fica em US$ |
| X, J7 e Axiom | Opcionais, desligados | Sim | Sem efeito nas regras |

## Uso medido

Cerca de 9 horas da 521, só chamadas que saíram pela rede.

| Fonte | Média por minuto | Pico | Limite gratuito encontrado | Folga |
|---|---:|---:|---|---|
| DEX Screener | 18,7 | 34 | Sem número na [documentação](https://docs.dexscreener.com/api/reference) para as rotas de preço, e 60 por minuto em outras (30/12/2026). Terceiros falam em 300 | Grande |
| GeckoTerminal | 1,0 | 4 | Cerca de 5 por minuto | **Pequena** |
| GoPlus | 1,3 | 7 | Sem chave, não confirmado | Desconhecida |
| Honeypot.is | 0,8 | 6 | Não publicado | Desconhecida |
| PublicNode | 3,4 | 21 | Não publica | Desconhecida |

O scanner experimental da P1, desligado, não consulta a GeckoTerminal: usa até 3 pedidos por minuto ao DEX Screener, pela parte dos estudos, e 3 à cadeia. Fontes e detalhes em [REVISAO-INTEGRACAO](../../REVISAO-INTEGRACAO.md), seção 5.
Em outra medida da 521, de cerca de 26 horas, o DEX Screener chegou a 36 por minuto sem nenhum HTTP 429. A GeckoTerminal recusou 79 consultas, 78 delas em uma sessão de uma build antiga, sem o limitador atual. Com ele, foi uma em cerca de 1.630. Latência p50, p95 e p99, em ms: DEX Screener 170, 227 e 396; PublicNode 143, 313 e 668; GoPlus 347, 736 e 1.006; GeckoTerminal 219, 430 e 531.

Não aumente o uso da GeckoTerminal. A cota sem chave é [de cerca de 5 por minuto e varia com a carga](https://docs.coingecko.com/docs/keyless-public-api). O motor pode pedir 6, e os estudos ficam com 1. Fontes e detalhes em [REVISAO-INTEGRACAO](../../REVISAO-INTEGRACAO.md), seção 5.

## Comportamentos que enganam

- **GoPlus responde imposto zero antes de medir.** Só vale quando `is_in_dex` é 1 e o mercado exato está em `dex`. A lista de donos de um token novo também atrasa (31/12/2026, [REVISAO-P2-SEGURANCA](../../REVISAO-P2-SEGURANCA.md)).
- **Nó público da Solana:** recusa um lote com duas buscas `getTokenAccountsByOwner` ou com cinco `getTransaction`, em qualquer ritmo (01/01/2027). `getTokenLargestAccounts` foi recusado em 5 de 5. `solana-rpc.publicnode.com` aceita no máximo 10 contas por pergunta e recusa mais com HTTP 403. `public.rpc.solanavibestation.com` encerrou a conexão em todas as tentativas feitas na nuvem e não foi provado. `getProgramAccounts` com filtro do token entrega todos os donos, até cerca de 14 mil registros.
- **`ethereum-rpc.publicnode.com`:** aceitou 9.900 blocos de eventos de um endereço em uma consulta e recusou 50.400, pedindo chave.
- **DEX Screener já recusou com HTTP 429 a menos de 30 pedidos por minuto** (01/01/2027, na nuvem, onde outros programas podem usar o mesmo endereço de internet). O limite das rotas de preço não é publicado.
- **DEX Screener não informa a hora do preço** e repete a mesma resposta por 25 a 30 s em cada endereço consultado. Dois endereços podem trazer fotos de momentos diferentes. O conteúdo novo já nasce cerca de 11 s atrás da cadeia, medido em um só pool por 11 minutos (PR 24).
- **O cabeçalho `Age` diz a idade da cópia, e a primeira resposta costuma vir sem ele.** Falta de `Age` não significa cotação nova.
- **GoPlus pode devolver leitura antiga.** Criador em 100% com 0 ou 1 holder apareceu em centenas de contratos novos. A resposta não traz data, então a causa é hipótese.
- **GoPlus sem campos de segurança** costuma ser token novo demais. O bloqueio é intencional.
- **O erro −32602 tem quatro causas:** bloco que ainda não chegou, período que o nó não guarda, resposta grande demais e pergunta errada. O texto diz qual. A partir da rodada P0, só o que pode passar é repetido, e `rpc_issues.csv` grava a causa.
- **Nós diferentes respondem de alturas diferentes.** −32001 e bloco nulo querem dizer que aquele servidor ainda não tem o bloco.
- **Lista vazia de eventos não prova que nada aconteceu.** Há nó que responde vazio para um período que ele não guarda.
- **Linhas idênticas em `api_health` são legítimas:** consultas iguais feitas no mesmo instante. Não provam gravação repetida (PR 23).
- **HTTP 200 vazio não é sucesso.** Conta como "sem conteúdo".
- **`owner()` e `paused()` ausentes** são normais em muitos contratos.
- **Honeypot.is responde 404** para token desconhecido. Não é queda da fonte.
- **Os nós oficiais da BNB Chain não aceitam `eth_getLogs`.** Não substituem o PublicNode nas transferências.

- **Um HTTP 429 vale para o programa inteiro.** A pausa do DEX Screener é única: a recusa ao scanner também cala o monitor de saídas (ver BUG_HISTORY). Com a opção `filas_saida`, desligada de fábrica, cada uso tem a sua pausa, as saídas têm 24 lugares reservados e a soma não passa de 60 por minuto. Elas só contam o que este programa pergunta: outro programa no mesmo endereço de internet fica fora da conta. Depois de um 429 sem prazo, os estudos ficam 610 s sem perguntar, com ou sem a opção (medido em 31/12/2026).
- **Origens de preço:** os endereços do DEX Screener são uma só, e os nós da BNB Chain também. As duas juntas são duas origens.
- **As listas do DEX Screener são quase só da Solana:** 26 de 30 perfis, nenhum da Ethereum (31/12/2026). `/latest/dex/pairs/{rede}` aceita 20 a 30 mercados por consulta, e a resposta vale 30 s.
- **PumpSwap tem reserva virtual.** O preço é (saldo real + reserva virtual) dividido pelo saldo do ativo. Sem ela, o erro foi de 6% a 21%. Ver [REVISAO-P2-SCANNER](../../REVISAO-P2-SCANNER.md).

## Limites dos nós das outras redes

Vistos em 12/2026. Os da Ethereum vêm de um [teste de terceiros](https://chainstack.com/learn/compare/free-ethereum-rpc/).

| Nó | Limite | O que o programa usa |
|---|---|---|
| Solana, público oficial | [100 pedidos em 10 s, e 40 do mesmo método](https://solana.com/docs/references/clusters). Não é feito para produção. `getTokenAccountsByOwner` em lote foi recusado com 429, e `getMultipleAccounts` não | Até 60 pedidos por minuto. Em 01/01/2027 os cabeçalhos mostraram cota por método a cada 10 s: 10 de `getProgramAccounts` e de `getSignaturesForAddress`, 50 de `getMultipleAccounts`. Recusou com cota sobrando e pediu 10 s. É o único gratuito que lista os donos de um token |
| `ethereum-rpc.publicnode.com` | Não publica. Respondeu 10 perguntas por pedido e milhares de blocos de eventos | Até 60 pedidos por minuto, 20 perguntas e 300 blocos |
| `eth.drpc.org` | 3 perguntas por pedido e 100 blocos de eventos | Até 30 pedidos por minuto |
| `rpc.flashbots.net` | 200 `eth_call` em 5 minutos | Só reserva, até 4 pedidos por minuto |

## O que falta para os estudos de cadeia

Sem chave, os nós guardam cerca de 9.500 blocos de eventos, uns 70 minutos. A origem do BNB de cada carteira e o histórico longo exigem uma conta gratuita na NodeReal (MegaNode), **não criada**. Cota, pausas e passos em [REVISAO-ACESSO-CADEIA](../../REVISAO-ACESSO-CADEIA.md) e [REVISAO-CARTEIRAS](../../REVISAO-CARTEIRAS.md).

## Custos de rede e de pool

Conferidos em 30/12/2026 e usados só pela execução simulada. A tabela com faixa, natureza e fonte está em `src/170-ExecucaoMercado.cs`.

| Rede | Gas de uma troca | Taxa do pool |
|---|---|---|
| BNB Chain | Cerca de US$ 0,005: 0,05 gwei publicado, 200 mil unidades supostas | [PancakeSwap](https://docs.pancake.xyz/trade/pancake-exchange/trade) V2 0,25%, V3 0,01 a 1%. [Four.meme](https://four-meme.gitbook.io/four.meme/guide/how-it-works) 1% |
| Ethereum | US$ 0,33 no dia, pelo [Etherscan](https://etherscan.io/gastracker) | [Uniswap](https://developers.uniswap.org/docs/protocols/protocol-fee/concepts/fees) V2 0,30%, V3 0,01 a 1% |
| Solana | [0,000005 SOL por assinatura](https://solana.com/docs/core/fees/fee-structure), mais prioridade suposta e depósito de 0,00204 SOL, devolvido ao fechar a conta do token | [PumpSwap](https://blofin.com/academy/education/pumpfun/pumpswap-fee-tiers-explained) 1,25% a 0,30% |

## Proteções existentes

Pausa compartilhada após HTTP 429, com respeito ao `Retry-After`. Nas redes novas, um nó que diz o prazo volta em um a cinco minutos, e nunca antes do que pediu. Os outros chegam a uma hora. Pausa após falhas seguidas no Honeypot.is. Orçamento próprio para a GeckoTerminal, com prioridade para o que importa. Evidência vence: 2 minutos para cotação e 5 para auditoria.

## Se precisar de reserva para `eth_getLogs`

A primeira candidata é a Ankr gratuita. Exige cadastro do Kauan, teste na BNB Chain e autorização. Só vale a pena se os erros medidos na 524 continuarem.
