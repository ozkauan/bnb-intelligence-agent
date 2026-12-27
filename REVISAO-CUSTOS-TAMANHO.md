# Revisão: custos das operações e tamanho de entrada

Item 7 do pedido de 27/12/2026. PR independente, sobre a integração 522 + 523 + 524 (PR 15). Não muda o número da build, a coorte, o valor de entrada, os limites nem qualquer regra do motor.

## Resumo

| Pergunta | Situação | Resposta |
|---|---|---|
| Os custos das duas operações foram calculados certo? | Confirmado | As cinco ordens batem com `custos.csv` até a nona casa |
| Existe dupla contagem? | Refutado no cálculo | Bruto menos os custos é igual ao líquido em cada ordem. Cada ordem paga gás uma vez, e a venda parcial paga a sua |
| As premissas são otimistas ou pessimistas? | Inconclusivo no gás, depende do item no resto | O gás parece pessimista, mas falta validar. A taxa é pessimista para troca direta e otimista para um terminal de 1% |
| Uma entrada maior melhora o resultado? | Inconclusivo | Dilui o gás. Com duas operações, não dá para concluir nada sobre lucro |
| US$ 25 e US$ 50 cabem hoje? | Refutado | O limite de exposição é US$ 15 e barra as duas |

## Segunda revisão (ChatGPT, commit f379108)

Os três pontos foram reproduzidos no commit revisado antes da correção, com dados fictícios.

| Ponto | Situação | Evidência em f379108 | Correção | Teste |
|---|---|---|---|---|
| 1. A ordem usava a saída futura | **Confirmado** | Duas compras no mesmo instante e capital para uma. Trocar só as saídas mudou a escolhida, de +3 para −1 | Vale a maior nota no momento da compra, depois a hora do sinal, a linha da captura e o contrato. É o critério do agente. Saída e resultado não entram | `tamanho ordem das entradas` |
| 2. A carteira não seguia as regras do agente | **Confirmado** | Quatro situações com número de compras diferente do Replay, na tabela abaixo | Nova modalidade **Agente**, que é o próprio Replay com outro valor de entrada. A conta antiga ficou como **Estimativa** | `tamanho regras do agente`, `tamanho igual ao motor` |
| 3. Casos sem cotação sumiam | **Confirmado** | 100 oportunidades, 35 sem cotação: a tela dizia “Comparável”, com 0 sem dados | Todas as oportunidades entram no denominador, com o motivo. O mesmo caso agora mostra “Cobertura insuficiente: 65% de 80%” | `tamanho cobertura` |
| 3b. Arquivos perdidos | **Confirmado** | Arquivo ilegível só era citado na aba Estratégias. Arquivo apagado não era notado | Lista dos arquivos gravados. Arquivo ilegível, ausente ou captura do Replay danificada impede “Comparável” | `tamanho arquivos perdidos` |

O ponto 3 também existia na aba **Estratégias**, com a mesma causa: as operações sem cotação não contavam como sem desfecho. Foi corrigido junto. O PR 15 sozinho ainda tem esse comportamento.

### Regras da carteira

| Regra | Estimativa | Agente, no laboratório |
|---|---|---|
| Perda não realizada | Ignorada | Conta na perda diária e no drawdown |
| Exposição | Custo da entrada | Maior valor entre custo restante e saída estimada |
| Posição sem cotação válida | Ignorada | Bloqueia compras. A tela mostra a parte das capturas sem preço |
| Venda parcial | Capital preso até o fim | Libera caixa e exposição na hora |
| Drawdown | Só no encerramento | Medido em cada captura, com posições abertas |
| Limite diário e perdas seguidas | Por dia local, ao encerrar | Por dia local, com realizado e aberto |
| Sobreposição | Todas as entradas prontas | Uma observação e uma ordem por vez, como no agente |
| Quarentena | Ignorada | Bloqueia até 30 minutos; depois vale zero nos limites |
| Reinício | Ignorado | A carteira e os limites continuam. **A pausa não é reproduzida**, ver limites |

Situações em que f379108 divergia do Replay: perda aberta (2 compras contra 1), venda parcial (1 contra 2), posição valorizada (2 contra 1) e drawdown aberto (2 contra 1).

### Laboratório, Replay e motor com as mesmas entradas

O teste `tamanho igual ao motor` move o motor real, com um servidor local de preços fictícios, e entrega as mesmas capturas ao Replay. Foram 8 sequências de 70 passos, com entradas de US$ 5, 10, 15 e 25, cotação ausente, liquidez zerada, vendas parciais e limites apertados.

- **560 passos com as mesmas posições, quantidades, caixa e motivo de bloqueio.** Foram 27 compras, 20 encerramentos e 8 vendas parciais.
- Os quatro bloqueios apareceram: exposição em 232 passos, limite diário ou sequência em 162, posição sem cotação em 59 e drawdown em 2.
- A carteira da aba de tamanhos termina igual à do motor em todas as sequências. Seis operações com a mesma entrada e saída na simulação isolada deram o mesmo resultado.
- Depois de reiniciar, o motor volta com o mesmo bloqueio e com as compras pausadas.

A carteira por tamanho só existe para a origem **Oportunidades das capturas**. Operações encerradas e rejeitadas do Shadow não são a sequência completa que a carteira viu, e a tela diz isso.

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

Os custos do agente são **premissas configuradas**. Nenhum foi medido em uma transação real, porque o programa não envia transações. A tela agora diz isso.

| Custo | Entra na simulação | Natureza do número |
|---|---|---|
| Pool (taxa da DEX) | Sim, dentro dos 0,8% | Premissa. A tabela oficial da DEX existe, mas o pool usado pode ter outra faixa |
| Terminal | Não é separado dos 0,8% | Hipótese. Só existe para quem opera por um terminal |
| Gás da troca | Sim, US$ 0,06 por ordem | Premissa. **US$ 0,005 é só uma hipótese de sensibilidade**, até haver comparação com transações equivalentes da mesma época |
| Imposto do token | Sim | Leitura de GoPlus ou simulação do Honeypot.is, não uma cobrança observada |
| Autorização do token | Não | Hipótese: uma transação a mais por token antes da primeira venda |
| Transação revertida | Não | Hipótese: paga gás e não executa. A frequência é desconhecida |
| Execução adversa | Só pelo desvio fixo de 1% | Premissa. Ataque de ordem intercalada não é medido |
| Impacto | Sim | Cálculo para pool V2 a partir da liquidez informada |


| Item | Configurado | Referência encontrada | Avaliação |
|---|---|---|---|
| Gás | US$ 0,06 por ordem | Hipótese, não medição. Preço padrão da rede de [0,05 gwei](https://cryptorank.io/news/feed/78c10-bnb-chain-officially-adopts-an-ultra-low-gas-fee-standard-of-0-05-gwei). Com 200 mil unidades de gás por troca (estimativa) e BNB perto de [US$ 447](https://blockchain.news/news/20261221-price-prediction-price-bnb-44750-sits-below-the-20-day), cerca de US$ 0,005 | Parece pessimista. Falta validar com transações reais equivalentes |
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
| Hipótese de troca direta (gás 0,005; taxa 0,25%) | +1,7947 | −0,8715 | +0,9232 |
| Hipótese de terminal (gás 0,005; taxa 1,25%) | +1,6575 | −0,9549 | +0,7027 |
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
| Exposição, drawdown e operações possíveis | Duas modalidades: **Agente**, com as regras do motor, e **Estimativa**. Cada uma com os limites atuais e com os limites em dólares multiplicados pela mesma proporção |
| Sensibilidade | Gás, desvio e os dois em dobro, com as mesmas ordens. A dica da célula e o CSV trazem também a simulação refeita, porque um custo maior antecipa o stop |
| Cobertura | Total de oportunidades, comparáveis, sem compra, sem cotação, incompletas, porcentagem e motivos, na tela e no CSV. O mínimo é 80%, o mesmo critério da aba Estratégias |
| Dados insuficientes e amostra | Só entram operações com resultado conhecido em todos os valores. A tela avisa abaixo de 60 operações ou de 10 horas distintas |

A tela descreve e não recomenda um valor. Nada é aplicado.

## Testes

| Teste | O que prova |
|---|---|
| `tamanho custos das duas operacoes` | As cinco ordens do diagnóstico, componente por componente, para sempre. Endereços e nomes fictícios |
| `tamanho simulacao` | Mesmo motor do laboratório em cada valor, custos que fecham, pool raso, stop que muda, dados ausentes fora da conta |
| `tamanho limites da carteira` | Exposição, saldo, posições, perda diária, perdas seguidas e drawdown |
| `tamanho ordem das entradas` | Saídas e resultados trocados, mesma escolha, igual à do Replay. Inclui 200 sorteios |
| `tamanho regras do agente` | Cada regra em que a estimativa e o agente divergem |
| `tamanho igual ao motor` | Motor real, Replay e laboratório, passo a passo |
| `tamanho cobertura` | 100 oportunidades com 35 sem cotação, o limite exato de 20% e os motivos |
| `tamanho arquivos perdidos` | Arquivo cortado, apagado, limpo de propósito e Replay danificado |
| `tamanho tela` | Não muda parâmetros, carteiras, ordens nem o valor de entrada |

## Limites

- **Sem amostra real.** O ZIP não traz as capturas do Replay, então a tela nova só foi testada com dados fictícios. Os números reais acima são de duas operações.
- **Reinício:** o agente volta com as compras pausadas até alguém ligar. As capturas não registram a pausa, então a modalidade Agente pode comprar em um período em que o agente real estava parado. Também não registram a observação e a ordem canceladas no reinício.
- **Cotações de outros tamanhos:** o monitor de 5 segundos só acompanha o que o agente tinha ou observava. Uma compra que só existiria com outro valor tem cotações mais espaçadas, e a tela mostra a parte sem preço.
- **Filtro de custo:** a captura guarda a resposta dos filtros para o valor em uso. Para os outros valores a regra de custo é refeita, mas um token que só passaria com uma entrada maior não aparece.
- **Arquivo de capturas:** acompanha cada token por 165 minutos. A lista de arquivos começa a valer nesta versão. Se a pasta inteira for apagada, não há como notar a falta, além das horas sem captura.
- Uma lacuna porque o computador estava desligado aparece em horas, mas não reprova a amostra, porque não se distingue de falta de atividade.
- O teste contra o motor usa um relógio acelerado e um servidor local. Não é uma execução de horas com fontes reais.
- Uma ordem maior poderia mudar o comportamento de outros participantes. Isso não é simulado.
- Usar um valor acima de US$ 15 exigiria mudar o limite de exposição, que é uma decisão do Kauan.
