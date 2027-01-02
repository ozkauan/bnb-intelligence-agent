# Histórico de builds

Atualizado em 02/01/2027. O número da build diz **quando** algo saiu. O motor (coorte) diz **quais regras** compravam e vendiam. Só amostras do mesmo motor se comparam.

| Build | Publicada | Motor | O que trouxe | Referência |
|---|---|---|---|---|
| **530** | 02/01/2027 | V7.4 | Solana e Ethereum em Paper Mode, desligadas, com carteira, custos e relatórios próprios. Análise pós-operação. Cartão de PnL e editor novos | [PR 66](https://github.com/ozkauan/bnb-intelligence-agent/pull/66), `1a28350`, [relatório](../../REVISAO-530.md) |
| 529 | 31/12/2026 | V7.4 | Interface ZIKAO, integridade financeira das carteiras, aba Prontidão, investigação de operações e estudos da P1, desligados | [PR 60](https://github.com/ozkauan/bnb-intelligence-agent/pull/60), `1551b71`, [relatório](../../REVISAO-529.md) |
| 528 | 31/12/2026 | V7.4 | Atualizador novo, com código de até 16 MiB e canal em dois formatos. Exportação da base de aprendizado que recusa apagar a última cópia das tabelas | [PR 57](https://github.com/ozkauan/bnb-intelligence-agent/pull/57), `6e894f9`, [relatório](../../REVISAO-INFRAESTRUTURA.md) |
| 527 | 29/12/2026 | V7.4 | Rodada P0, só medição: risco de rug pull, carteiras ligadas, acesso próprio à BNB Chain e base de dados para aprendizado. Consultas novas desligadas | [PR 34](https://github.com/ozkauan/bnb-intelligence-agent/pull/34), [relatório](../../REVISAO-527.md) |
| 526 | 28/12/2026 | V7.4 | Histórico permanente, dois indicadores de validação, exportações conferidas, comparação entre versões e estudos desligados por padrão | [PR 27](https://github.com/ozkauan/bnb-intelligence-agent/pull/27), `c0e001a`, [relatório](../../REVISAO-526.md) |
| 525 | 27/12/2026 | V7.4 | PnL geral compartilhável, abas de histórico e posições, cartão sobre o vídeo inteiro com áudio | [PR 25](https://github.com/ozkauan/bnb-intelligence-agent/pull/25), `0120187` |
| 524 | 27/12/2026 | **V7.4** | Integridade das cotações, quarentena de liquidez, narrativas, portfólio, relatórios automáticos, laboratório de estratégias e hora da rede | [PR 15](https://github.com/ozkauan/bnb-intelligence-agent/pull/15), `b8c8de2`, [relatório](../../REVISAO-INTEGRACAO.md) |
| 522 e 523 | Dentro da 524 | V7.4 | Nunca saíram com número próprio | [522](../../REVISAO-522.md), [523](../../REVISAO-523.md) |
| 521 | 27/12/2026 | V7.3 | Origem dos dados, funil, custos, diagnóstico e validação de 72 horas | [PR 8](https://github.com/ozkauan/bnb-intelligence-agent/pull/8), `1256e5a`, [relatório](../../REVISAO-521.md) |
| 520 | 26/12/2026 | V7.3 | Interface nova | [PR 7](https://github.com/ozkauan/bnb-intelligence-agent/pull/7), `20729a8` |
| 519 | 26/12/2026 | V7.3 | Código dividido em `src/`, mesmo programa da 518 | [PR 5](https://github.com/ozkauan/bnb-intelligence-agent/pull/5), `9345672` |
| 518 | 26/12/2026 | **V7.3** | Estabilidade e recuperação de falhas. Inclui a 516, do replay | [PR 6](https://github.com/ozkauan/bnb-intelligence-agent/pull/6), `233b9c5`, [relatório](../../REVISAO-518.md) |
| 515 | 26/12/2026 | **V7.2** | Limite diário, stop sem GoPlus e setup Narrativa | [PR 1](https://github.com/ozkauan/bnb-intelligence-agent/pull/1), `40aa23d`, [relatório](../../REVISAO-515.md) |
| 501 a 514 | 23 a 26/12/2026 | Até V7.0 | Construção inicial, sem PR | `git log --first-parent main` |

- 516 e 517 não foram publicadas com número próprio.
- O motor foi lido do código de cada commit. As datas são do commit na `main`, no horário de São Paulo.
- A 530 não mudou o motor da BNB: decisões idênticas às da 529 em 84.076 linhas, com as opções novas desligadas.
- A 529 não mudou o motor: decisões idênticas às da 528 em 84.076 linhas, com as opções novas desligadas.
- A 528 não mudou o motor: decisões idênticas às da 527 em 84.076 linhas.
- A 527 não mudou o motor: decisões idênticas às da 526 em 84.076 linhas. Uma recusa definitiva da cadeia chega cerca de 1,4 s antes, porque deixou de ser repetida.
- A 526 não mudou o motor: decisões idênticas às da 525 em 84.076 linhas.
- A 525 não mudou o motor: as alterações ficam em telas, cartão e vídeo.
- Nenhuma build concluiu as 72 horas de validação. Ver [VALIDATION](VALIDATION.md).

Ao publicar, acrescente uma linha aqui e atualize [PROJECT_STATE](PROJECT_STATE.md).
