# Revisão da build 524, parte 1: portfólio avançado

Base: branch da build 522 (PR 13), já com as quarentenas, a carteira única e as fichas. Item 6 do pedido de 27/12/2026. Não muda o número da build, a coorte nem nenhuma regra do motor.

Com a 522, cada posição é reconhecida pelo próprio número, e o agrupamento por narrativa usa a narrativa gravada na compra. Operações antigas continuam como “Sem registro”.

> **Não mesclar sozinho.** Todo merge na `main` dispara a publicação. Este PR deve entrar junto com os demais da 524, depois da 522 e com autorização do Kauan.

## O que já existia e foi mantido

Patrimônio, caixa, PnL, histórico, comparação de carteiras, custos, resultados e exportações continuam nas mesmas abas. A build 524 acrescenta as abas **Encerradas**, **Desempenho** e **Calendário**, um painel de desempenho na visão geral e os filtros de período personalizado, versão do motor e estratégia.

| Pedido | Onde está |
|---|---|
| Posições abertas, operações individuais | Visão geral e Histórico (já existiam) |
| Posições encerradas | Encerradas: uma linha por posição, com cada compra e venda abaixo |
| Melhores e piores operações | Desempenho |
| PnL realizado e não realizado, comprado, vendido, transações, retorno, acerto, profit factor, expectativa | Visão geral e Desempenho |
| Drawdown máximo e curva de patrimônio | Desempenho e Visão geral |
| Calendário diário | Calendário |
| Por estratégia, carteira, narrativa e período | Desempenho › Agrupar por |
| 24 horas, 7 dias, 30 dias e personalizado | Barra do portfólio |

## Como as contas são feitas

As posições são reconstruídas do histórico da carteira (`src/90-LivroPosicoes.cs`), sem gravar nada nele.

- **Comprado** é o dinheiro que saiu do caixa e **vendido** é o que voltou, já sem gas, taxa, imposto, desvio e impacto. Por isso o resultado é sempre líquido.
- Várias compras do mesmo token com a posição aberta formam uma só posição. Hoje o motor não faz isso, mas a conta já está coberta por teste.
- Uma venda parcial entra no PnL do dia em que ocorreu. A posição só conta como encerrada, com acerto ou perda, na venda final.
- O resultado registrado pelo motor é conferido com a soma das operações. Se diferirem em mais de meio centavo, a posição aparece em amarelo com a diferença.
- Compra ausente do histórico, encerramento sem registro ou operação antiga sem contrato aparecem como `ND`, nunca como zero.
- Empate não é acerto nem perda. Sem nenhuma perda, o profit factor aparece como "Sem perdas", não como infinito.
- Menos de 20 encerradas aparece como amostra insuficiente. Se o período mistura versões do motor, a tela avisa e oferece o filtro.
- Carteiras são comparadas lado a lado e nunca somadas.

## Histórico de patrimônio

O arquivo da carteira guarda só 10.000 pontos, com pelo menos 7 segundos entre eles. Isso cobre de um a poucos dias, então a curva de 30 dias e o drawdown máximo do período não eram possíveis.

O novo arquivo `patrimonio-v1.json` guarda um resumo por hora de cada carteira (abertura, máxima, mínima, fechamento e queda interna) e, depois de 60 dias, um por dia. O drawdown continua exato, porque a queda interna de cada hora é guardada. Se o arquivo falhar, a curva usa os pontos recentes e o motor não é afetado.

**Limite:** o que já foi descartado pelas carteiras antes desta versão não pode ser recuperado. A dica do indicador mostra desde quando há registro.

## Testes

Mono no Linux, com servidor de API simulado. O resultado no Windows aparece nas verificações do PR.

| Teste | Resultado |
|---|---|
| Suíte completa: 29 grupos anteriores e 7 novos | Nenhuma falha |
| Decisões comparadas com a 521 | 84.076 linhas idênticas |
| Drawdown pelo resumo × ponto a ponto, 4.000 valores | Igual, também depois de virar resumo diário |
| Posições abertas e fechadas pelas ordens do próprio motor | Soma dos resultados igual à variação do caixa |
| 5.000 posições na carteira | De 9 a 23 ms por atualização, conforme a aba |
| Quatro defeitos colocados de propósito | Três acusados de primeira. O quarto, posição aberta com venda parcial contada como resultado desconhecido, revelou um teste faltando, que foi criado e agora o acusa |

## Limites

- **Só dados fictícios até aqui.** As telas e contas não foram conferidas com as carteiras reais do Kauan.
- **Desempenho por narrativa** aparece como "Sem registro". A operação ainda não guarda a narrativa da entrada, e reclassificar depois usaria informação posterior. O campo `EntryNarrative` entra pela 522, e a leitura é ligada quando esta branch for refeita sobre ela.
- O drawdown vale para a carteira inteira. Com filtro de estratégia ou versão, a tela usa a queda do PnL acumulado.
- A posição é identificada por contrato e hora da primeira compra. Quando a 522 trouxer `PositionId`, ele passa a ser usado.

## Arquivos

Novos: `src/90-LivroPosicoes.cs` (contas), `src/91-JanelaPosicoes.cs` (telas), `tests/Build524.cs`.
Alterados: `src/48-JanelaPortfolio.cs` (abas e filtros) e `src/33-JanelaDiagnosticos.cs` (uma chamada no registro de 30 segundos).

## Telas

Dados fictícios, usados só nos testes.

| | |
|---|---|
| ![Visão geral](docs/interface/41-portfolio.png) | ![Encerradas](docs/interface/42-encerradas.png) |
| ![Desempenho](docs/interface/43-desempenho-1366.png) | ![Calendário](docs/interface/44-calendario-1366.png) |
