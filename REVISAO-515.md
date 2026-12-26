# V7.2, Build 515: revisão do Claude

Base revisada: commit `5ea81d8` (V7.1, Build 514). Continua somente paper.
Este arquivo serve para passar o contexto entre Claude e ChatGPT.

## Erros corrigidos

| Erro | Efeito na 514 | Correção |
|---|---|---|
| Datas do histórico voltavam em UTC após reiniciar | No Brasil, perdas feitas depois das 21h saíam do limite diário e da sequência de perdas | `LocalTimes` ao carregar; `DailyHalt` compara data local |
| O monitor de 5s apagava `NarrativeScore` e zerava `VolumeGrowth` | Observações do setup Narrativa eram canceladas com "Setup mudou" | Nota preservada; `CarryVolume` compara amostras com 25s ou mais |
| Sem GoPlus por mais de 5 min, a saída era ignorada | Stop loss, prazo e trailing não disparavam | `Position.LastSellTax`: último imposto confirmado, só em posições abertas |
| Entrada exige cotação de até 45s, mas a renovação só ocorria após 65s | Candidatos entre 45s e 65s eram recusados | Renovação após 25s |
| 404 do Honeypot.is contava como queda da fonte | Dois tokens desconhecidos pausavam a fonte para todos | 400 e 404 não contam como falha |
| Janela on-chain fixa em 150 blocos | Com blocos de 0,45s, cobria só 67s | 667 blocos, cerca de 5 min |
| Candles pediam sempre o token "base" do GeckoTerminal | Se a ordem do par fosse outra, vinha o gráfico do token errado e era descartado | Pede pelo endereço do contrato |
| Compra manual exige cotação de 12s, mas nada a renovava; venda podia falhar sem aviso | Botões manuais recusavam ou não faziam nada | A ordem busca a cotação do par antes e mostra o erro |

## Novidades

- **Poderes do dono (GoPlus):** `owner_change_balance`, `can_take_back_ownership`, `hidden_owner` e `selfdestruct` bloqueiam novas entradas. Taxa modificável, pausa de transferências e outros aparecem como aviso, sem bloquear.
- **Motivo do bloqueio na tela:** o painel mostra "ENTRADAS BLOQUEADAS" e a razão.
- **Testes de regressão:** `MainForm.RegressionTest` roda dentro de `--self-test-quiet`, usado pelo GitHub Actions e pelo atualizador.

## Estatísticas

As regras de entrada mudaram, então o motor passou de `V7.0` para `V7.2`. Os resultados novos ficam em uma coorte separada e o histórico antigo é preservado.

## Limites conhecidos

- O replay não simula observação, fila nem saídas dinâmicas. (Resolvido na 516, veja `REVISAO-516.md`.)
- Candles podem ter minutos sem negócio, então a "janela de 6 min" pode cobrir mais tempo.
- O Top EOA do GoPlus exige 10 carteiras comuns em uma lista que costuma trazer muitos contratos. Quase sempre dá ND, e o token depende da segunda fonte.
- LP bloqueado é exibido, mas não filtra entradas.
- Não há evidência de rentabilidade.
