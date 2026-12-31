# Rodada P1.1, frente D: conciliação de custos

31/12/2026. **Em revisão**, sem merge, publicação ou número de build. Nada daqui muda saldo, ordem, parâmetro ou a entrada de US$ 5. O simulador de execução continua desligado de fábrica.

## Laboratório 43 do Duet: pendente

Nenhum arquivo do laboratório 43 está no projeto. Falta o ZIP original, com:

1. o relatório do laboratório;
2. a tabela de casos, com entradas e resultado esperado de cada um;
3. o código ou a planilha que calculou os resultados;
4. as premissas usadas: gas, preço do BNB, taxas dos pools e regra de arredondamento.

Nenhum caso dele foi suposto. No lugar, os oito pontos do pedido foram conferidos por uma referência independente. Quando os arquivos chegarem, cada caso reproduzível vira uma linha em `tests/CustosReferencia.cs`.

## Como foi conferido

`tests/referencia/custos.py` refaz as operações com números inteiros e arredondamento para baixo em cada divisão, como os contratos fazem. Não usa nada do programa. São 23 casos com resultado esperado, que o teste C# `p1.1 custos referencia` compara com o simulador.

**O simulador do PR 39 errava 10 dos 23 casos. Agora os 23 conferem.** Tolerância de US$ 0,000001 em US$ 5 com uma carteira e dez vezes isso com várias, mais a menor unidade do token.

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

Todos **confirmados** e corrigidos. As regras passaram de X1 para X2: comparações das duas não se misturam.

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

A conferência com a carteira também ficou mais exigente: aceitava até meio centavo por operação e agora aceita um milionésimo da entrada, ou US$ 0,000001 abaixo de US$ 1.

**Um teste da P1 mudou.** `p1 execucao conta` exigia que a rede cheia ignorasse o gas lido, que é o defeito 2. Agora exige o contrário e tem dois casos a mais.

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
- Quatro grupos novos: `p1.1 custos referencia`, `simulador`, `conta` e `no programa`.
- Suíte completa no Windows: ver o PR.

## Limites

1. Nenhuma transação real foi medida. Gas, espera e falhas continuam premissas.
2. A referência confere a conta, não as premissas. Taxa de pool errada passaria pelas duas.
3. O mínimo da curva vem da [página da Four.meme](https://four-meme.gitbook.io/four.meme/guide/how-it-works), sem leitura do contrato. O valor em dólar acompanha o preço do BNB.
4. As ordens da frente entram em partes iguais. A diferença medida foi de até 0,0002% da entrada.
5. Na PumpSwap a taxa sai do dinheiro, e a conta a tira dos tokens na venda. A diferença é de segunda ordem e não foi corrigida.
6. O risco somado das carteiras (`src/172`) não guarda a taxa no pool entre uma venda e outra.
7. As três operações reais da 521 não foram recalculadas com as regras X2.
8. Operação encerrada segundos antes de o programa cair pode não virar fato para a prontidão. Ela continua no CSV.

## Depende de autorização

- Trocar gas, taxa ou impacto do motor, com coorte nova.
- Impedir que carteiras do agente comprem juntas no mesmo pool acima de um tamanho. Em US$ 5 o efeito é de 0,16 ponto.
