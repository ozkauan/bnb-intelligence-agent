# Hipóteses e experimentos

Atualizado em 27/12/2026. **Nada aqui influencia compras ou saídas.** Uma hipótese só vira regra com amostra suficiente, validação em período separado, autorização e coorte nova.

## Hipóteses

| # | Hipótese | Situação | O que falta |
|---|---|---|---|
| H1 | O agente tem vantagem depois dos custos | **Não comprovada** | Centenas de operações na mesma coorte. Critérios no [ROADMAP](../../ROADMAP.md#critérios-antes-de-sequer-discutir-dinheiro-real) |
| H2 | As regras da 524 melhoram o resultado da 521 | Inconclusiva | Operações reais da 524. Os casos conhecidos são poucos |
| H3 | Entrada maior rende mais | Inconclusiva | Dilui o gas, mas aumenta também a perda. Acima de US$ 15 não cabe no limite atual |
| H4 | Os sete critérios econômicos evitam perdas | Aguarda a 524 publicada, versão E1 | 30 operações em cada grupo |
| H5 | Outro stop, alvo ou trailing é melhor | Aguarda a 524 publicada | 60 operações no desenvolvimento e 30 na validação |
| H6 | Manter uma parcela depois da parcial melhora o resultado | Inconclusiva, fica 50% e 50% (PR 22) | 60 operações no desenvolvimento e 30 na validação. Ajudou nas duas vencedoras da 521 e piorou, na média, as rejeitadas do Shadow que chegaram ao alvo |
| H7 | Prioridade de consulta reduz o atraso do stop | Em estudo na frente B | Comparação com a 524 original |
| H8 | Narrativa social antecipa alta | Sem dados | Fonte social ligada e 30 resultados com controle |
| H9 | O primeiro contrato de um nome é mais seguro | **Refutada como proteção** | A maioria dos primeiros também perdeu a liquidez |
| H10 | O mais antigo ou de maior market cap dura mais | Inconclusiva | 30 disputas em dias diferentes. Havia 10 |
| H11 | As rejeições do agente descartam oportunidades boas | Inconclusiva | Repetir em sessão nova. As regras foram escritas depois de ver os dados |
| H12 | O gas configurado é alto demais | Inconclusiva | Comparar com transações reais equivalentes |

## Laboratórios

| Onde | O que compara | Versão | PR |
|---|---|---|---|
| Laboratório › Estratégias | 25 variações contra a original | | 14, no 15 |
| Laboratório › Critérios em teste | 7 filtros econômicos | E1 | 13, no 15 |
| Narrativas › Desempenho social | Preço depois da narrativa, com controle | S1 | 10, no 15 |
| Laboratório › Tamanho da entrada | US$ 5, 10, 15, 25 e 50 | | 16 |
| Laboratório › Risco | Monte Carlo, limites e atrasos | | 19 |
| Narrativas › Concorrentes e Disputas | Contratos com o mesmo nome | R1 | 17 |
| Laboratório › Oportunidades rejeitadas | Qualidade das rejeições | R2 | 18 |
| Laboratório › Posições vencedoras | 10 formas de vender depois do alvo | | 22 |
| Replay | Regras do motor sobre capturas | Motor | Publicado |

As versões "R" dos PRs 17 e 18 são independentes e não se comparam. No PR 18, registros R1 e R2 não se somam. O PR 17 chama de pool esvaziado menos de 10% da liquidez, e o PR 18, até 1%.

## Regras de um experimento

1. Escreva a hipótese, o limite e a data de corte **antes** de ver o resultado.
2. Desenvolva no período mais antigo e valide no mais recente. Período usado para decidir não valida de novo.
3. Informe quantas variações foram testadas.
4. Conte todos os casos no denominador, inclusive os sem dados, com o motivo.
5. Mostre "amostra insuficiente" abaixo do mínimo.
6. Mudou um limite, muda a versão.
7. Operações repetidas, do mesmo token ou da mesma hora, não são independentes.

## Limites das amostras atuais

- O ZIP do diagnóstico não traz as capturas do replay, então os laboratórios não rodam sobre ele.
- As capturas ficam guardadas por 14 dias, no máximo.
- Fora das posições, as leituras são espaçadas. Um stop curto pode parecer melhor do que é.
- Preço do Shadow não é execução. Alta depois de uma rejeição não é lucro perdido.
