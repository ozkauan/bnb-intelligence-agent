# Revisão: custos das operações e tamanho de entrada

Item 7 do pedido de 27/12/2026. PR independente, sobre a integração 522 + 523 + 524 (PR 15). Não muda o número da build, a coorte, o valor de entrada, os limites nem qualquer regra do motor.

## Resumo

| Pergunta | Situação | Resposta |
|---|---|---|
| Os custos das duas operações foram calculados certo? | Confirmado | As cinco ordens batem com `custos.csv` até a nona casa |
| Existe dupla contagem? | Refutado no cálculo | Bruto menos os custos é igual ao líquido em cada ordem. Cada ordem paga gás uma vez, e a venda parcial paga a sua |
| As premissas são otimistas ou pessimistas? | Depende do item | O gás é pessimista. A taxa é pessimista para troca direta e otimista para um terminal de 1%. Ver a tabela abaixo |
| Uma entrada maior melhora o resultado? | Inconclusivo | Dilui o gás. Com duas operações, não dá para concluir nada sobre lucro |
| US$ 25 e US$ 50 cabem hoje? | Refutado | O limite de exposição é US$ 15 e barra as duas |

## Auditoria das duas operações

Sessão 20261227-032143-9ab32790. A é a GMC e B é a 量子狗. Imposto verificado de 1% em cada lado, gás de US$ 0,06 por ordem, taxa de 0,8% e desvio de 1%.

| Ordem | Bruto | Gás | Taxa | Imposto | Desvio | Impacto | Líquido |
|---|---:|---:|---:|---:|---:|---:|---:|
| A, compra | 5,0000 | 0,0600 | 0,0400 | 0,0485 | 0,0490 | 0,0005 | 4,8020 |
| A, venda de 50% | 4,0221 | 0,0600 | 0,0322 | 0,0398 | 0,0402 | 0,0003 | 3,8496 |
| A, venda final | 2,8238 | 0,0600 | 0,0226 | 0,0280 | 0,0282 | 0,0002 | 2,6848 |
| B, compra | 5,0000 | 0,0600 | 0,0400 | 0,0485 | 0,0490 | 0,0008 | 4,8017 |
| B, venda | 4,1588 | 0,0600 | 0,0333 | 0,0412 | 0,0416 | 0,0006 | 3,9822 |
| **Total** | | **0,3000** | **0,1680** | **0,2060** | **0,2080** | **0,0024** | |

- Custo total de US$ 0,8844. Resultado de +1,5344 em A e −1,0178 em B, somando +0,5166.
- Quantidade comprada em A: 4,801963 ÷ 0,001096 = 4.381,35 tokens. Cada venda usou metade dela.
- O impacto usa a liquidez de cada momento e é a fórmula exata de um pool de produto constante.
- **O bruto não é o resultado sem custos.** O bruto de US$ 1,4010 é o efeito do preço sobre os tokens que sobraram depois dos custos da compra. Sem nenhum custo, as mesmas ordens dariam US$ 1,4587. Os US$ 0,0577 de diferença são o ganho que os tokens não comprados teriam rendido. É uma definição, não uma dupla contagem.
- O preço de saída da A repetiu uma foto antiga. Aqui só o custo foi auditado. A decisão está no relatório das operações do PR 15.

## Premissas

| Item | Configurado | Referência encontrada | Avaliação |
|---|---|---|---|
| Gás | US$ 0,06 por ordem | Preço padrão da rede de [0,05 gwei](https://cryptorank.io/news/feed/78c10-bnb-chain-officially-adopts-an-ultra-low-gas-fee-standard-of-0-05-gwei). Com 200 mil unidades de gás por troca (estimativa) e BNB perto de [US$ 447](https://blockchain.news/news/20261221-price-prediction-price-bnb-44750-sits-below-the-20-day), cerca de US$ 0,005 | Pessimista. Cobre prioridade e falhas, que não são simuladas à parte |
| Taxa | 0,8% por lado | [0,25% na PancakeSwap V2; de 0,01% a 1% na V3](https://docs.pancake.xyz/trade/pancake-exchange/trade). Um terminal como o GMGN cobra [1%](https://cryptopotato.com/gmgn-review/) | Pessimista em troca direta. Otimista em terminal, que soma perto de 1,25% com o pool |
| Desvio | 1% por lado, sempre contra | Não medido | Conservador em mercado calmo. Pode ser otimista em queda rápida |
| Impacto | Metade da liquidez em cada lado | Vale para pool V2. Em pool concentrado depende da faixa de preço, que o DEX Screener não informa | Incerto em pools V3 |
| Desvio e impacto juntos | Os dois são cobrados | O desvio cobre a mudança do preço até a execução; o impacto, a própria ordem | Coisas diferentes. Nestas entradas o impacto foi 0,3% do custo |
| Base da taxa | Valor bruto dos dois lados | O pool cobra depois do imposto do token | Pessimista em US$ 0,0003 por ordem |

Não são simulados: autorização de venda do token, transação que falha, ataque de ordem intercalada e retirada da liquidez durante a execução. São omissões otimistas.

As mesmas ordens com outras premissas, entrada de US$ 5:

| Premissa | A | B | Soma |
|---|---:|---:|---:|
| Configurada (gás 0,06; taxa 0,8%) | +1,5344 | −1,0178 | +0,5166 |
| Troca direta (gás 0,005; taxa 0,25%) | +1,7947 | −0,8715 | +0,9232 |
| Terminal (gás 0,005; taxa 1,25%) | +1,6575 | −0,9549 | +0,7027 |
| Gás em dobro | +1,3330 | −1,1273 | +0,2056 |
| Desvio em dobro | +1,4001 | −1,0994 | +0,3007 |
| Gás e desvio em dobro | +1,2003 | −1,2079 | −0,0076 |

Nenhuma premissa foi alterada. A recomendação é manter as atuais durante as 72 horas, para não misturar amostras, e medir o gás real em uma etapa própria.

## As duas operações com cada valor

**Mesmas ordens da 521**, com o preço, a liquidez e o momento registrados. Só os custos foram recalculados. Dois casos não são amostra.

| Entrada | A | B | Bruto | Custo fixo | Custo total | % da entrada | Líquido | Líquido com gás e desvio em dobro |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| US$ 5 | +1,53 | −1,02 | +1,40 | 0,30 | 0,88 | 8,8% | +0,52 | −0,01 |
| US$ 10 | +3,27 | −1,93 | +2,82 | 0,30 | 1,48 | 7,4% | +1,34 | +0,60 |
| US$ 15 | +5,00 | −2,84 | +4,24 | 0,30 | 2,08 | 6,9% | +2,16 | +1,20 |
| US$ 25 | +8,45 | −4,68 | +7,07 | 0,30 | 3,29 | 6,6% | +3,78 | +2,38 |
| US$ 50 | +17,05 | −9,31 | +14,15 | 0,30 | 6,41 | 6,4% | +7,74 | +5,26 |

A porcentagem é sobre a soma das duas entradas. O resultado em dólares cresce quase na proporção da entrada, para o lucro e para a perda.

Pool da GMC no momento da compra:

| Entrada | Alta para empatar | Alta até o alvo de 30% | Queda até o stop de 20% | Exposição | Cabe no limite de US$ 15 |
|---:|---:|---:|---:|---:|---|
| US$ 5 | 8,41% | 40,55% | 13,02% | 5 | Até três juntas |
| US$ 10 | 7,14% | 39,10% | 14,17% | 10 | Uma por vez |
| US$ 15 | 6,73% | 38,64% | 14,54% | 15 | Uma por vez |
| US$ 25 | 6,44% | 38,32% | 14,81% | 25 | Não |
| US$ 50 | 6,30% | 38,21% | 14,95% | 50 | Não |

**O tamanho muda a saída.** O stop olha o resultado líquido. Com US$ 5 os custos já deixam a posição em −7,85% no instante da compra, e uma queda de 13,02% no preço basta para o stop. Refazendo a B com as regras de saída da 524 sobre as cotações de monitor e scanner do ZIP, a entrada de US$ 5 sai cerca de 30 segundos antes das demais e perde 20,5%, contra 21,5% a 22,1%. É uma reconstrução aproximada, porque o ZIP não traz a hora de cada consulta.

## O que foi acrescentado

**Laboratório › Tamanho da entrada** repete cada operação do laboratório com US$ 5, 10, 15, 25 e 50. Se o valor em uso for outro, ele entra na lista. A comparação roda junto com a das estratégias, em segundo plano, e tem exportação em CSV.

![Tamanho da entrada, com dados fictícios](docs/interface/52-laboratorio-tamanhos.png)

| Pedido | Como é calculado |
|---|---|
| PNL bruto e líquido | Média por operação. Bruto é o líquido mais todos os custos |
| Break-even | Mediana da alta necessária no momento da compra |
| Custos fixos e variáveis, impacto | Recalculados para cada valor, com a liquidez e o imposto de cada ordem |
| Exposição, drawdown e operações possíveis | Carteira simulada em ordem de tempo, com os limites atuais e com os limites em dólares multiplicados pela mesma proporção |
| Sensibilidade | Gás, desvio e os dois em dobro, com as mesmas ordens. A dica da célula e o CSV trazem também a simulação refeita, porque um custo maior antecipa o stop |
| Dados insuficientes e amostra | Só entram operações com resultado conhecido em todos os valores. Abaixo de 60, a tela avisa amostra insuficiente |

A tela descreve e não recomenda um valor. Nada é aplicado.

## Testes

| Teste | O que prova |
|---|---|
| `tamanho custos das duas operacoes` | As cinco ordens do diagnóstico, componente por componente, para sempre. Endereços e nomes fictícios |
| `tamanho simulacao` | Mesmo motor do laboratório em cada valor, custos que fecham, pool raso, stop que muda, dados ausentes fora da conta |
| `tamanho limites da carteira` | Exposição, saldo, posições, perda diária, perdas seguidas e drawdown |
| `tamanho tela` | Não muda parâmetros, carteiras, ordens nem o valor de entrada |

## Limites

- **Sem amostra real.** O ZIP não traz as capturas do Replay, então a tela nova só foi testada com dados fictícios. Os números reais acima são de duas operações.
- A carteira simulada segura o dinheiro e a exposição até a última venda. No agente, a venda parcial libera uma parte antes.
- O drawdown é medido no encerramento das operações. A maior perda com a posição aberta aparece em “Pior momento”.
- Uma ordem maior poderia mudar o comportamento de outros participantes. Isso não é simulado.
- Usar um valor acima de US$ 15 exigiria mudar o limite de exposição, que é uma decisão do Kauan.
