# V7.2, Build 516: replay com fila e saídas dinâmicas

Base: Build 515 (`40aa23d`). Continua somente paper.
As regras de compra e venda ao vivo não mudaram, então o motor continua `V7.2` e a coorte de resultados é a mesma.

## O que distorcia o resultado do replay

| Lacuna na 515 | Efeito no resultado | Correção |
|---|---|---|
| Comprava na captura seguinte, sem observação nem fila | Contava compras que o agente ao vivo cancela e usava outro preço de entrada | Observação de 8 a 90s com atividade nova, depois fila de até 45s, depois compra |
| Vendia 100% no take profit | Cortava os maiores ganhos e ignorava a devolução de lucro e o gas extra da venda parcial | Venda de 50%, trailing e saída por queda de 50% da liquidez, com a mesma regra do agente (`ExitRules`) |
| Só via um ciclo a cada 30s ou mais | Stop e alvo disparavam tarde, em um preço que o monitor de 5s não teria usado | As leituras do monitor de 5s passam a ser gravadas |
| Ignorava a idade da cotação | Podia usar preço de até 2 min como se fosse atual | Mesmos limites do agente: 12s na compra, 15s na saída, 20s na observação, 45s na entrada |
| Sem imposto recente, pulava a saída | Escondia perdas | Usa o último imposto conhecido, como ao vivo |
| Sem limite de exposição nem drawdown | Seguia comprando quando o agente pararia | Mesmos limites de risco, incluindo perda aberta |
| Dia virava à meia-noite UTC | No Brasil, a perda diária zerava às 21h | Dia local |
| Stress dobrava também a tolerância de preço | O cenário ruim aceitava ordens que o agente recusa | Só os custos pioram |

### Medida em preços gerados

Comparei os dois replays em 112 meios dias de preços aleatórios sem tendência, em dois níveis de oscilação, com $5 por compra e os limites padrão.

| | Oscilação menor, 515 | 516 | Oscilação maior, 515 | 516 |
|---|---|---|---|---|
| Resultado médio por operação | -$0,50 ± 0,19 | -$0,57 ± 0,17 | -$0,43 ± 0,12 | -$0,35 ± 0,12 |
| Melhor operação | $1,82 | $2,61 | $2,32 | $5,70 |
| Observações que viraram compra | sem registro | 81% | sem registro | 39% |

A diferença na média está dentro da margem de erro. O que muda de forma clara é o formato: ganhos maiores aparecem e muitas ordens se perdem. Isso mostra como os dois replays se comportam, **não** quanto o agente ganha ou perde com tokens reais. Sem vantagem de entrada, os dois perdem os custos.

## Como ler a tela

- **PnL c/ abertas:** resultado incluindo posições ainda abertas. ND quando falta preço recente.
- **Compras/obs.:** compras feitas sobre observações iniciadas. O motivo das perdas aparece ao passar o mouse.
- **Lacunas:** vezes em que uma posição ficou mais de 60s sem preço.
- **Ordens sem captura na janela:** o replay não sabe o que teria acontecido e não conta como compra.
- São necessários 20 ciclos novos. As capturas da 515 não têm volume, setup nem hora da cotação, então são ignoradas, sem serem apagadas pelo replay.

## Limites que continuam

- **Não há evidência de rentabilidade.** Nenhum teste foi feito com capturas reais desta versão.
- O monitor de 5s só grava tokens que o agente observava, tinha na fila ou em carteira. Com o Auto Paper desligado há só os ciclos de 30s ou mais: menos ordens são confirmadas e as saídas atrasam. O mesmo vale se o replay escolher um token que o agente não escolheu.
- O replay não acelera nem atrasa a rede: usa a hora em que as capturas foram gravadas.
- Observação e fila também avançam nas capturas de ciclo. Ao vivo, só avançam no monitor de 5s.
- Supõe Auto Paper e monitor de saídas sempre ligados. Pausas, F12 e reinícios aparecem só como lacunas.
- Preço é o publicado pela DEX Screener, não uma troca executada. Impacto usa a fórmula aproximada de liquidez. MEV, transação que falha, gas variável e nossa própria influência no preço não são simulados.
- Entre duas leituras o preço pode cruzar o stop ou o alvo e voltar sem ser visto.
- Cada ciclo guarda até 90 tokens. Um token fora dessa lista não existe para o replay.
- Os filtros de segurança são gravados como passaram na hora. Mudar um filtro ou custo exige capturas novas.
- Cada período começa com carteira nova e sem posições. Os períodos inicial e posterior vêm de um só trecho do mercado, e o histórico cobre cerca de um dia de uso contínuo.
- 20 ciclos é o mínimo para funcionar, não para concluir algo.
