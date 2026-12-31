# Rodada P1, frente D: realismo do Paper Mode

> Corrigido na rodada P1.1, com as regras X2 e X3: a curva de lançamento, as carteiras juntas, o limite em que o impacto fica no pool e outros pontos. Onde os dois divergirem, vale [REVISAO-P11-CUSTOS](REVISAO-P11-CUSTOS.md).

30/12/2026. Situação: **em revisão**, sem merge, publicação ou número de build. As opções vêm **desligadas**. Nada daqui muda saldo, ordem, entrada de US$ 5 ou parâmetro.

## O que foi feito

Um segundo cálculo de cada operação, ao lado do motor. Ele parte dos custos que a carteira já gravou, refaz a conta do agente centavo por centavo e troca uma premissa por vez. As sete linhas somam exatamente a diferença:

1. gas, autorização e depósito
2. taxas do pool e do terminal
3. preço na execução
4. base do imposto
5. impacto no pool
6. ordens juntas no mesmo pool
7. falhas

| Arquivo | Conteúdo |
|---|---|
| `src/170-ExecucaoMercado.cs` | Pools V2, V3 concentrada e curva de lançamento. Custos de BNB Chain, Ethereum e Solana, cada um com faixa, natureza (publicado, observado ou hipótese) e fonte |
| `src/171-ExecucaoConta.cs` | A conta dupla, 12 cenários, 5 mercados e a tabela de US$ 5 a US$ 1.000 |
| `src/172-ExecucaoRisco.cs` | Base para o futuro: risco somado de várias carteiras por rede, token e pool, e curva de custo por tamanho. Só mede, não sugere tamanho |
| `src/173-ExecucaoEstudo.cs` | Preço medido depois de cada ordem, leitura das reservas na BNB Chain e comparação das carteiras |
| `src/174-JanelaExecucao.cs` | Tela **Laboratório › Experimentos › Execução**, relatório, registros `execucao_simulada` e `execucao_medidas`, e exportação |

Duas opções novas em Configurações. "Execução simulada com custos completos" não faz consultas. "Reservas do pool para a execução simulada" lê a BNB Chain e exige também o acesso experimental.

## Resultado: US$ 5 a US$ 1.000

Ida e volta com preço parado e imposto zero, em % da entrada. "Agente" é o cálculo atual, com gas de US$ 0,06, taxa de 0,8% e desvio de 1%, igual em todas as redes. O desvio de 1% por lado foi mantido nas duas contas, porque aqui não há preço medido.

| Mercado, pool de US$ 50 mil | 5 | 10 | 25 | 50 | 100 | 250 | 500 | 1.000 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Agente | −5,96 | −4,82 | −4,22 | −4,17 | −4,43 | −5,47 | −7,24 | −10,62 |
| BNB, PancakeSwap V2 | −2,72 | −2,66 | −2,71 | −2,88 | −3,25 | −4,37 | −6,18 | −9,61 |
| BNB, V3 de 1% | −4,16 | −4,06 | −4,04 | −4,07 | −4,17 | −4,49 | −5,03 | −6,09 |
| BNB, curva de lançamento (corrigida) | −20,39 | −11,23 | −5,79 | −4,21 | −4,45 | −5,18 | −6,39 | −8,71 |
| Ethereum, Uniswap V2 | −16,76 | −9,73 | −5,59 | −4,37 | −4,04 | −4,74 | −6,41 | −9,76 |
| Solana, PumpSwap novo | −4,60 | −4,57 | −4,64 | −4,81 | −5,17 | −6,25 | −8,00 | −11,32 |

| BNB V2 de US$ 50 mil, cenário | 5 | 100 | 1.000 | Agente em 5 |
|---|---:|---:|---:|---:|
| Queda de 20%, e mais 5% até a venda entrar | −24,59 | −24,95 | −29,63 | −25,01 |
| Rede cheia e uma tentativa perdida por lado | −13,98 | −3,81 | −9,67 | −5,96 |
| 95% da liquidez retirada | −3,09 | −9,94 | −46,64 | −6,32 |
| Pool vazio ou venda bloqueada | −100 | −100 | −100 | −100 |
| Três carteiras juntas, para a última da fila (corrigida) | −2,88 | −6,24 | −32,01 | −5,96 |
| Terminal que cobra 1% por lado | −4,66 | −5,17 | −11,35 | −5,96 |

Nos dois cenários em que o preço anda até a ordem entrar, o preço medido fica no lugar do desvio fixo. Por isso eles não se comparam direto com os outros.

A retirada de liquidez parece leve em US$ 5 porque o cenário mantém o preço. Uma retirada real costuma vir com queda ou com o pool vazio.

A tabela completa tem 1.440 linhas (5 mercados, 3 liquidezes, 12 cenários e 8 entradas). Para gerar: variável `BNB_EXECUCAO_CSV` com o caminho do arquivo e `Testes.exe --so "p1 execucao cenarios"`.

## Hipóteses

| Hipótese | Situação | Evidência | Limite |
|---|---|---|---|
| O cálculo atual é otimista em entradas de US$ 5 na BNB Chain | **Refutada nas premissas publicadas**, com preço parado: ele cobra 5,96% e a conta experimental, 2,72%. De 3,24 pontos, 2,16 vêm do gas e 1,08 da taxa do pool | Tabela acima. Gas padrão de 0,05 gwei, taxa V2 de 0,25% | Nenhuma transação real foi medida. Com taxa de terminal de 1%, o custo volta a 4,66% |
| O mesmo cálculo serve para outras redes | **Refutada**: em US$ 5, a Ethereum custa 16,76%, quase três vezes o que o agente cobraria | Gas de 30/12/2026 | O gas da Ethereum muda muito em um dia |
| O custo menor torna o agente rentável | **Inconclusiva**. Custo mais exato não é vantagem | | Três operações reais |
| O desvio fixo de 1% representa o preço da execução | **Inconclusiva, com sinal contra**. Nas três operações reais com custos gravados, a linha do preço foi a maior de todas em uma delas e inverteu o ganho das outras linhas. A causa provável foi uma venda com cotação que já tinha mudado | Diagnóstico da 521, conferido à parte | 6 de 8 ordens com preço medido, uma sessão, motor antigo. A 524 já corrigiu a cotação repetida |
| O impacto calculado é exato | **Refutada para entradas grandes**. O agente cobra o impacto nos dois lados. Se ninguém negociar no meio, a venda recebe de volta o próprio impacto, e em US$ 1.000 o custo cai de 9,61% para 2,46% | Conta do pool V2, à mão e em teste | A verdade fica entre os dois limites, e a tela mostra os dois |
| Carteiras que compram juntas não se afetam | **Refutada**: três carteiras de US$ 100 no mesmo pool levam o custo da última de 3,25% para 6,24%, com média de 4,75% | Cenário "juntas" | O motor trata cada carteira sozinha |
| Trocas revertidas são frequentes nas ordens do agente | **Inconclusiva**. Só há taxas de todas as carteiras, com robôs | Fornecedor de robôs, 25/12/2026 | Por isso a falha é um cenário, e não entra na conta principal |

**Estudos do Duet.** Só o PDF da revisão estava acessível, sem os ZIPs originais. No estudo 10, US$ 5 em pool de US$ 10 mil custava 3,29% na BNB, 9,42% na Solana e 9,73% na Ethereum. Aqui: 2,88%, 4,74% e 16,90%. **Nenhum dos três confirma o outro estudo** (corrigido em 31/12/2026, com o laboratório 43). Na BNB os números só ficam próximos porque duas premissas se cancelam: o terminal de 0,95% por lado, que só o estudo 10 cobra, e o desvio fixo de 1%, que só esta conta tem. Na Solana a diferença vem da prioridade com gorjeta e do terminal, e não do depósito de 0,00204 SOL, que o estudo 10 não cobra. Na Ethereum vem do gas. A [comparação](REVISAO-P11-CUSTOS.md#laboratório-43-do-duet) tem os números. O estudo 28 (dividir a ordem multiplica o custo de rede) é a conta das primeiras colunas da tabela, e o risco por ativo, pool e rede virou o "risco somado". O estudo 42 não é usado como prova de resultado. Nenhum código do Duet foi copiado.

## Como o preço é medido

- Vale o primeiro preço **novo** do mesmo pool, de 2 a 17 segundos depois da ordem. Conteúdo repetido não conta. Com a leitura da cadeia, valem as reservas de um bloco até 30 segundos depois.
- Sem medida, fica o desvio fixo do agente, a linha vale zero e a tela diz quantas ordens foram medidas.
- O preço é posterior à ordem, e por isso só existe no resultado. Nunca é atributo de decisão nem entra no `ReadingBoard`.
- O custo de rede usado é o conhecido na hora da ordem. Um custo lido depois não a altera.

## Decisões e testes

- 11 grupos `p1 execucao`, com 4.000 operações sorteadas que batem com a carteira, conta feita à mão, V2 e V3 lidas de uma cadeia simulada, reinício e limites.
- A mesma sessão com o estudo ligado e desligado dá a mesma carteira. As decisões têm 84.076 linhas, iguais às da referência, também com todos os estudos ligados.
- Hash da parte `decisao` igual: `10463bed6ef8e08c`. Só o hash `estudo` mudou.
- Consumo no máximo guardado (5.000 medidas e 2.500 operações): 2,7 MB em disco, 3,9 MB de memória, 63 ms para refazer tudo. A leitura do arquivo levou 0,9 s em segundo plano, no Mono. Limite de 50 MB.
- Consultas: nenhuma na primeira opção. Na segunda, até 3 pedidos por ordem simulada na primeira vez que o pool aparece e 1 nas seguintes.

## Limites

1. As unidades de gas, a prioridade na Solana e a espera até o bloco são hipóteses. As taxas dos pools são publicadas.
2. O nome da corretora não diz a versão do pool. Sem leitura na cadeia, uma V3 é tratada como V2 com taxa de 0,25%.
3. Na V3 só a faixa atual de liquidez é lida. Troca que passa dela é marcada.
4. A leitura na cadeia nunca rodou na rede real: o ambiente de testes não alcança os nós.
5. Quando uma compra andaria mais que o desvio configurado, a tela conta o caso. Ela não supõe que a troca falhou.
6. Operações anteriores à 521 não têm custos gravados e ficam sem comparação, com o motivo.
7. Imposto é o que o agente conhecia na ordem. Imposto que muda depois não aparece.
