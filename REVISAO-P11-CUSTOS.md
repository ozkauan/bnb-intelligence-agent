# Rodada P1.1, frente D: conciliação de custos

31/12/2026. **Em revisão**, sem merge, publicação ou número de build. Nada daqui muda saldo, ordem, parâmetro ou a entrada de US$ 5. O simulador de execução continua desligado de fábrica.

## Laboratório 43 do Duet

O pacote chegou em 31/12/2026. Ele confrontou o PR 39 (regras X1) com o estudo 10 por uma conta própria em frações exatas, e propôs oito testes em C# que **nunca tinham sido compilados**.

**Resultado: a conta dele está certa, e a investigação que ela abriu achou quatro defeitos nossos que os 23 casos anteriores não viam.** Todos no mesmo lugar: o limite "o preço da nossa compra fica no pool". O resultado principal, os 5,96% do motor e os 2,72% da conta experimental não mudaram.

| Conferência | Resultado |
|---|---|
| Os 16 testes em Python e as dez tabelas dele, repetidos aqui | Passaram, e as tabelas saíram idênticas |
| Os 78 valores no C# do PR 39 (`afbb591`, X1) | **78 iguais** |
| Os 78 valores no C# da integração (`07ed405`, X2) | **78 iguais** |
| Os 78 valores no C# corrigido (X3) | **72 iguais e 6 diferentes de propósito**, todos do R4 |

R1 e R8 valem para três redes, então são 90 comparações, com tolerância de 1e-9.

| Teste | O que mede | Valores | X1 | X2 | X3 |
|---|---|---:|---|---|---|
| R1 | Motor atual | 6 | iguais | iguais | iguais |
| R2 | Preço parado | 18 | iguais | iguais | iguais |
| R3 | Premissas do estudo 10 na nossa conta | 9 | iguais | iguais | iguais |
| R4 | O impacto da compra fica no pool | 9 | iguais | iguais | **6 mudam**, Solana igual |
| R5 | Moeda da rede 10% mais cara | 9 | iguais | iguais | iguais |
| R6 | Terminal de 1% por lado | 9 | iguais | iguais | iguais |
| R7 | Uma tentativa revertida por lado | 9 | iguais | iguais | iguais |
| R8 | Venda bloqueada | 3 | iguais | iguais | iguais |

**Nenhuma mudança de X1 para X2 mexeu nesses valores.** As correções da X2 tratam de curva, imposto, várias carteiras e gas lido, que o laboratório não cobre. O item 4 da X2 passou a guardar a taxa das *outras* carteiras no pool. A da *nossa* compra continuava fora, e é isso que o R4 aponta (item 9).

Os seis valores que mudaram, custo em % da entrada, pool de US$ 50 mil:

| Rede | Entrada | Antes (X1 e X2, valor do Duet) | Agora (X3) |
|---|---:|---:|---:|
| BNB Chain | US$ 5 | 2,684687 | 2,684638 |
| BNB Chain | US$ 50 | 2,499487 | 2,499000 |
| BNB Chain | US$ 500 | 2,476768 | 2,471987 |
| Ethereum | US$ 5 | 16,729695 | 16,729644 |
| Ethereum | US$ 50 | 3,991866 | 3,991291 |
| Ethereum | US$ 500 | 2,713053 | 2,707328 |

Os 78 valores e os dois lados dos que mudaram estão em `tests/CustosDuet43.cs`, grupo `p1.1 custos duet 43`.

### O que se sustenta e o que não

| Afirmação do laboratório | Avaliação |
|---|---|
| Os dois estudos não medem a mesma operação: pool de US$ 10 mil contra 50 mil, outro gas, outro terminal | **Confirmada** |
| Na BNB Chain em US$ 5, a proximidade vem de duas premissas que se cancelam | **Confirmada** no C#: só o terminal de 0,95% soma 1,84 ponto, só tirar o desvio de 1% desconta 1,98, e os dois juntos mudam 0,10. O laboratório publica +1,86 e −1,96 porque faz a média de todas as ordens de troca. **A proximidade não confirma nenhum dos dois estudos** |
| Na Solana a diferença é a prioridade com gorjeta, e na Ethereum o gas | **Confirmada** como conta. Qual gas é o certo continua sem medição |
| O resíduo é só arredondamento, até 0,004 ponto | **Confirmada**. Prova que a contabilidade fecha, e não que as premissas valem |
| A divisão da diferença entre as premissas | **Vale como convenção.** O total é exato. A parcela de cada uma depende da ordem, e o laboratório avisa isso |
| O impacto que fica no pool não guarda a taxa, com diferença de 0,11 ponto em US$ 500 num pool de US$ 10 mil | **Confirmada em parte.** A taxa explica 0,022. Os outros 0,089 são o desvio fixo de 1%, que a conta dele deixa no pool como se fosse dinheiro. O desvio é um preço pior, e não um depósito: continua fora |
| O mesmo na Solana | **Não aplicada.** Na PumpSwap a maior parte da taxa vai para o criador e para o protocolo |

Diferenças de premissa, sem defeito de nenhum lado: metade do impacto devolvida (o programa mostra os dois limites, e o valor do laboratório fica entre eles nos cinco casos testados), 1% de vendas impedidas e tentativa revertida pagando 60% do gas.

**Limites do laboratório:** só pools V2, uma carteira, preço parado e sem retirada de liquidez. O R8 não cobra o gas de uma venda tentada e recusada. Nenhuma transação real foi medida.

## Como foi conferido

`tests/referencia/custos.py` refaz as operações com números inteiros e arredondamento para baixo em cada divisão, como os contratos fazem. Não usa nada do programa. São 28 casos com resultado esperado, que o teste C# `p1.1 custos referencia` compara com o simulador.

**O simulador do PR 39 errava 10 dos 23 primeiros casos, e a X2 errava os 5 acrescentados depois do laboratório 43. Agora os 28 conferem.** Tolerância de US$ 0,000001 em US$ 5 com uma carteira e dez vezes isso com várias, mais a menor unidade do token.

| Ponto | Resultado | Evidência |
|---|---|---|
| Arredondamento | **Sem defeito.** O corte do contrato não aparece em tokens com 9 ou 18 casas. Num token sem casas decimais, de US$ 0,013, custa até US$ 0,003 em US$ 5 | 3 casos |
| Gas e autorização | **Dois defeitos**, itens 2 e 3 | 2 casos e `p1.1 custos simulador` |
| Impostos | Certo com uma carteira. **Defeito** com várias e no limite "o impacto fica no pool", itens 4 e 6 | 4 casos |
| Slippage | **Lacuna**: ordem que passaria do desvio era contada só na compra e só pelo preço, item 7 | `p1.1 custos simulador` |
| Impacto no pool | Fórmula V2 certa. **Defeito** quando o preço medido difere do preço da ordem, item 5 | Mesma conta por dois caminhos |
| Taxa do pool | V2 certa. **Defeito** na curva, item 1 | 4 casos |
| Tentativas fracassadas | Certas dentro da operação. **Lacuna** nas ordens que nunca viraram compra, item 8 | 1 caso e `p1.1 custos simulador` |
| Várias carteiras no pool | **Defeito** pequeno na conta e um texto errado na P1, item 4 | 6 casos |

## Defeitos e lacunas do simulador

Todos **confirmados** e corrigidos. As regras passaram de X1 para X2 (itens 1 a 8) e para X3 (9 a 12): comparações de versões diferentes não se misturam. A X2 nunca saiu destas branches.

| # | Defeito | Causa | Impacto | Correção |
|---|---|---|---|---|
| 1 | A curva da Four.meme ignorava a taxa mínima | A tabela citava o mínimo de 0,001 BNB, e a conta usava só o 1% | **Grande:** ida e volta de US$ 5 custa 20,39%, e não 4,17%. Em US$ 25, 5,79% e não 4,11%. Acima de US$ 46 nada muda | Mínimo por troca, tirado do dinheiro, como no contrato |
| 2 | "Rede cheia" podia custar menos que a rede normal | O cenário usava a tabela mesmo com um gas lido maior | Só com gas lido acima de US$ 0,14 | A leitura vira o piso do cenário |
| 3 | Venda revertida não pagava a autorização do token | A autorização só era cobrada na venda que entrava | US$ 0,001 por operação na BNB Chain | Cobrada na primeira tentativa, uma vez |
| 4 | As carteiras da frente colocavam no pool dinheiro que não chega lá | Gas, taxa do terminal e imposto delas não eram descontados, e a taxa da V2 não ficava no pool | Até 1,7% da entrada, em US$ 1.000 num pool de US$ 10 mil. Em US$ 5, 0,03% | Uma ordem de cada vez, com os descontos |
| 5 | Preço medido depois da ordem usava a liquidez do preço antigo | A liquidez da fonte não acompanhava o preço | Pequeno em US$ 5 | A liquidez anda com o preço, como nas reservas lidas |
| 6 | O limite "o impacto fica no pool" ignorava o imposto da compra | Contava os tokens recebidos, e não os que saíram do pool | US$ 8,6 em US$ 500, com imposto de 10% | Conta os tokens que saíram |
| 7 | Venda que passaria do desvio não era contada, nem a causada pelas outras carteiras | Só a alta antes da compra era vista | O custo parecia possível em ordens que a rede reverteria | Nova contagem de compras e vendas, na tela e em `ordens_alem_do_desvio` |
| 8 | Ordem perdida na fila não custa nada | O motor cancela sem cobrar, e o simulador só via operações feitas | Cada compra revertida pagaria cerca de US$ 0,005 | Contagem à parte, **fora da soma**, porque a carteira só guarda as recentes |
| 9 | O limite "o impacto fica no pool" perdia a taxa da nossa compra | Só o valor sem taxa entrava nas reservas | 0,00005 ponto em US$ 5 e 0,005 em US$ 500, no pool de US$ 50 mil | A taxa fica no pool nas V2 da BNB Chain e da Ethereum |
| 10 | **O mesmo limite mostrava lucro numa retirada de liquidez** | Os tokens da compra eram tirados de um pool já esvaziado, e o preço dele disparava | **Grande no limite:** 66 linhas da tabela com lucro sem alta. US$ 250 num pool de US$ 10 mil com 95% retirado davam +US$ 4.509 no lugar de −US$ 119. Em US$ 5, no mesmo pool, 0,82% de custo no lugar de 4,47% | O que a compra deixou encolhe junto com o pool. Um teste novo proíbe lucro sem alta em toda a tabela |
| 11 | O mesmo limite, com várias carteiras, só guardava a nossa compra | As outras vendiam no pool sem que as compras delas tivessem ficado | Última de três, pool de US$ 50 mil: em US$ 5, 2,84% no lugar de 2,76%. Em US$ 1.000, 27,74% no lugar de 16,56% | As compras de quem vende antes também ficam |
| 12 | O risco somado das carteiras não guardava a taxa entre uma venda e outra | Mesma causa do item 9, em `src/172` | Menos de 0,01% do valor em duas vendas de US$ 100 num pool de US$ 10 mil | A taxa da venda anterior fica no pool |

Os itens 9 a 11 só mudam a coluna do limite. O resultado experimental, as sete parcelas e a tabela abaixo são os mesmos da X2 nas 1.440 linhas.

A conferência com a carteira também ficou mais exigente: aceitava até meio centavo por operação e agora aceita um milionésimo da entrada, ou US$ 0,000001 abaixo de US$ 1.

**Dois testes da P1 mudaram.** `p1 execucao conta` exigia que a rede cheia ignorasse o gas lido, que é o defeito 2. Agora exige o contrário e tem dois casos a mais. `p1 execucao risco somado` exigia a soma sem a taxa no pool, o defeito 12, e agora usa a fórmula do contrato, uma venda de cada vez.

## Várias carteiras no mesmo pool

A P1 disse que três carteiras de US$ 100 "pagam 6,24% cada". **Isso está errado:** 6,24% é o custo da última da fila. A primeira paga 3,25%, e a média é 4,75%.

Ida e volta em % da entrada, PancakeSwap V2 de US$ 50 mil, preço parado:

| Entrada | Sozinha | Média das três | Última | Motor |
|---:|---:|---:|---:|---:|
| **US$ 5** | −2,72 | −2,80 | −2,88 | −5,96 |
| US$ 25 | −2,71 | −3,10 | −3,48 | −4,22 |
| US$ 100 | −3,25 | −4,75 | −6,24 | −4,43 |
| US$ 1.000 | −9,61 | −21,21 | −32,01 | −10,62 |

Com desvio de 1%, a terceira compra seria **revertida** a partir de US$ 13 num pool de US$ 10 mil, US$ 64 num de US$ 50 mil e US$ 316 num de US$ 250 mil. Acima disso, o custo da última é teórico: na rede ela não compraria.

## O motor

| Hipótese | Situação | Evidência |
|---|---|---|
| A fórmula de custo do motor está errada | **Refutada** com uma carteira. Com o mesmo gas e a mesma taxa da rede, ela difere da referência em até 0,013% em US$ 5 e 0,055% em US$ 1.000, sempre cobrando a mais | `PaperMath` contra a referência, 12 combinações de entrada, pool e imposto |
| Os valores configurados são os da rede | **Refutada** na BNB Chain: gas de US$ 0,06 e taxa de 0,8% são altos para uma V2. É o que leva de 2,72% a 5,96% em US$ 5 | Premissas publicadas, não uma transação medida |
| O motor é otimista em US$ 5 | **Refutada** nas premissas publicadas para pools V2, mesmo na última de três carteiras. Seria otimista na curva, mas ele não compra em curva | `PoolIdentity.Executable` |
| O motor é otimista em entradas grandes com várias carteiras | **Confirmada** a partir de cerca de US$ 100 num pool de US$ 50 mil | Tabela acima |

**Nenhum arquivo do motor mudou.** Trocar gas, taxa ou impacto muda saldo e decisões, exige coorte nova e depende do Kauan.

## Conta de cada operação encerrada

`src/175-ConciliacaoCustos.cs` refaz cada operação encerrada sem chamar o cálculo do motor. Confere a soma dos componentes, o valor de cada ordem, a quantidade de tokens vendida contra a comprada e o resultado gravado. Uma venda repetida depois de reiniciar aparece como "vendeu mais tokens do que a posição tinha".

- Fica sempre ativa, não consulta a rede e nunca corrige nada.
- Publica `custo_conciliado` para a prontidão: um fato por operação encerrada na sessão. Operação sem dados não vira fato bom nem ruim.
- Vai no diagnóstico em `custos_conciliados.csv`. O relatório aparece com o simulador ligado ou quando algo não confere.

## Decisões e testes

- `--decisoes` e `--decisoes-estudos`: 84.076 linhas, idênticas às da 527. Só o hash `estudo` mudou.
- Cinco grupos novos: `p1.1 custos referencia`, `simulador`, `duet 43`, `conta` e `no programa`.
- Suíte completa no Windows: ver o PR.

## Limites

1. Nenhuma transação real foi medida. Gas, espera e falhas continuam premissas.
2. A referência confere a conta, não as premissas. Taxa de pool errada passaria pelas duas.
3. O mínimo da curva vem da [página da Four.meme](https://four-meme.gitbook.io/four.meme/guide/how-it-works), sem leitura do contrato. O valor em dólar acompanha o preço do BNB.
4. As ordens da frente entram em partes iguais. A diferença medida foi de até 0,0002% da entrada.
5. Na PumpSwap a taxa sai do dinheiro, e a conta a tira dos tokens na venda. A diferença é de segunda ordem e não foi corrigida.
6. No limite "o impacto fica no pool", cada ordem só conhece as carteiras que vieram antes dela. A primeira da fila aparece como se estivesse sozinha.
7. As três operações reais da 521 não foram recalculadas com as regras X3.
8. Operação encerrada segundos antes de o programa cair pode não virar fato para a prontidão. Ela continua no CSV.

## Depende de autorização

- Trocar gas, taxa ou impacto do motor, com coorte nova.
- Impedir que carteiras do agente comprem juntas no mesmo pool acima de um tamanho. Em US$ 5 o efeito é de 0,16 ponto.
