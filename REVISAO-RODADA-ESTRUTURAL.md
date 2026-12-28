# Rodada estrutural: relatório consolidado para revisão independente

28/12/2026, terceira versão, depois da segunda auditoria do ChatGPT. Pronto para a revisão final. Base: `main` na build 525 (`0120187`, motor V7.4). Só Paper Mode. **Nada foi mesclado, publicado nem instalado.** Escrito pelo Claude, que também escreveu o código.

Cada afirmação diz se foi **medida**, **estimada** ou se é **hipótese**. Os testes usam só dados fictícios. Os totais das hipóteses do Shadow vêm de um diagnóstico real da 521, sem valores nem horários de operações.

## 1. Conclusão

- **Segunda auditoria:** os dois apontamentos se confirmaram e foram corrigidos (seção 2).
- **Primeira auditoria:** **cinco defeitos confirmados e corrigidos** (itens 1, 3, 4, 5 e 6), a atribuição de horas do item 7 também, e o modelo híbrido do item 2 foi implementado. Duas partes não se confirmaram (seção 3). Essas correções foram aceitas na segunda auditoria.
- Commit candidato único: `f06ad6b`, no [PR 26](https://github.com/ozkauan/bnb-intelligence-agent/pull/26), que serve só para teste e **não deve ser mesclado**.
- **Recomendação:** não publicar antes da revisão final. Se ela aprovar, publicar os PRs 23, 18 e 24 em uma só versão, com autorização explícita do Kauan.

## 2. Segunda auditoria

| Apontamento | Resultado | O que acontecia | Correção | Teste | Código |
|---|---|---|---|---|---|
| 1. Reconstrução de diagnósticos | **Confirmado** | Só a quantidade de lacunas do histórico era comparada. Além disso, o LEIA-ME era escrito antes da conferência e podia dizer "Conferida" enquanto a tela dizia o contrário | Cada exportação guarda um SHA-256 do histórico entregue: início, limite, intervalos ausentes e o conteúdo de cada linha, lido da tabela já limpa. "Conferida" exige essa identidade e a dos registros. LEIA-ME e tela usam o mesmo texto. Exportação antiga, sem a identidade, aparece como **não comprovada** | `526 refazer com identidade`, 71 verificações: lacunas diferentes na mesma quantidade, histórico indisponível, conteúdo alterado, recuperação parcial e reconstrução legítima | [`HistorySeal`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/18-Exportacoes.cs#L14), [`Against`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/18-Exportacoes.cs#L64), [`RedoTo`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/18-Exportacoes.cs#L120) |
| 2. Rejeições do Shadow | **Confirmado** | Coorte e estratégia usavam só o horário. No teste A, B e A de novo, a coorte A recebia 90 rejeições, 30 delas de B. Nada separava as carteiras | Build, motor, parâmetros, coorte, carteira e estratégia são gravados na hora da rejeição. `Refused` e `RefusedLost` só usam o que esse registro comprova. O restante aparece como "sem atribuição", só na referência geral do período. `Market` usa a amostra comprovada de cada lado e não existe por estratégia | `evolucao atribuicao`, 19 verificações, que falha se a regra antiga voltar | [`Belongs`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/99-Evolucao.cs#L107), [`Refusals`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/99-Evolucao.cs#L118), [`Compare`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/99-Evolucao.cs#L150) |

`Identity`, em `src/99-Novidades.cs`, continua só com os registros, de propósito. Assim os cortes antigos ainda podem ser comparados, e o histórico tem a identidade própria. As duas são exigidas.

## 3. Primeira auditoria

| Item | Resultado | O que acontecia | Correção | Teste | Código |
|---|---|---|---|---|---|
| 1. Retomada de pausas | **Confirmado** | Um trecho salvo em pausa voltava sem nova verificação. Uma queda era ignorada. Com outros parâmetros, as horas ficavam presas à coorte antiga, sem motivo registrado | Toda abertura confere encerramento, build de origem, compatibilidade direta com ela, coorte, parâmetros, relógio e prazo de 30 min. Sem prova, o trecho termina com o motivo | `526 retomada reaberta` | [`Refused`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/75-Estabilidade.cs#L134), [`ClockMoved`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/75-Estabilidade.cs#L145) |
| 2. Modelo híbrido | **Implementado** | Só existia a contagem seguida | Observação acumulada por coorte e estabilidade seguida, separadas na tela, nos diagnósticos e nos relatórios. Uma nunca completa a outra | `526 dois indicadores` | [`Observation`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/75-Estabilidade.cs#L244) |
| 3. Exportações | **Confirmado** | O marcador avançava sem `historico.csv`, ou com arquivo retirado pela limpeza. Tamanho igual valia como conteúdo igual | O marcador só avança para o que foi escrito, relido e entregue. O conteúdo é conferido por soma. O que faltou é pedido de novo | `526 entrega das exportacoes`, `novidades` | [`Write` e `Settle`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/18-Exportacoes.cs#L42) |
| 4. Isolamento do Shadow | **Confirmado** no PR 18 | Um 429 do acompanhamento leve pausava também as cotações das posições | Desligado por padrão. Cota, conexão e pausa próprias, reserva para o monitor e parada de uma hora no primeiro 429 | `rejeicoes isolamento`, `rejeicoes cota` | [`SpareQuota`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/84-CotaExperimental.cs#L11), [`CensusYields`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/84-JanelaRejeicoes.cs#L71) |
| 4. Estudo das saídas e DEX Screener | **Não confirmado** | O estudo do PR 24 não consulta essa fonte. Só observa as cotações que o motor já pediu | A função que consultava, sem uso no programa, foi para os testes | `saidas: reserva do agente` | [`src/69-ProtecaoSaidas.cs`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/69-ProtecaoSaidas.cs) |
| 4. Estudo das saídas e BNB Chain | **Achado na conferência** | Lia primeiro o mesmo nó principal do agente, e uma recusa parava só aquele nó | Não usa mais esse nó, e a primeira recusa para o estudo inteiro por 5 min ou mais | `saidas: reserva do agente` | O mesmo arquivo |
| 5. Tamanho da entrada | **Confirmado** | Usava a última coorte com posições encerradas | Só a coorte ativa e a carteira exibida. Sem dados, a tela diz isso. Os sete dias viraram 168 h observadas e operações em 7 dias. Os US$ 5 não mudam | `evolucao tamanho`, `evolucao na janela` | [`SizeOf`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/99-JanelaEvolucao.cs#L84) |
| 6. Comparação entre versões | **Confirmado** | Valia o calendário. Parâmetros desconhecidos ou misturados só geravam aviso | 72 h válidas de cada lado, operações em 3 dias, e impedimento com parâmetros desconhecidos ou misturados, cobertura ruim ou amostra concentrada | `evolucao leituras` | [`Compare`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/99-Evolucao.cs#L150) |
| 7. Resumo por hora | **Confirmado** | A hora inteira ia para a última configuração | Uma parte por build, motor, parâmetros, sessão e coorte. Hora antiga misturada fica sem atribuição | `526 horas divididas` | [`HistoryHours`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/18-JanelaHistorico.cs#L210) |
| 7. Espaço | **Complementado** | O aviso só vinha no limite | Avisos com 7 dias, com 1 dia e com pouco disco, e indicação de cobertura incompleta | `526 espaco e cobertura` | [`WatchSpace`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/18-TelaHistorico.cs#L117) |
| 7. Arquivamento em outra pasta | **Avaliado e recusado** | Os registros fechados já são compactados no lugar, e o original só sai depois de a cópia ser conferida | Nenhuma. Outra pasta usaria o mesmo disco. O limite pode ir até 20 GB, e nada é apagado | | |

## 4. Evidências no mesmo commit `f06ad6b`

| Teste | Resultado medido |
|---|---|
| Suíte completa, Windows | 158 grupos, **298.204 verificações, 0 falhas** ([rodada](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52220010514)) |
| Suíte completa, Linux | 155 grupos, 297.361 verificações, 0 falhas |
| Decisões contra a 525 | 84.076 linhas idênticas: 12.000 tokens fictícios, 4 carteiras, 1.954 operações |
| Contrato | decisão `e40193a7311eaaef`, contagem `18823eeb06489e39`, estudos `012cf2bfe8837a00` |
| Persistência e migração, exportação, isolamento | Grupos das seções 2 e 3, dentro das duas suítes |

**Atualização real a partir da 525.** O código publicado da 525 gravou uma pasta fictícia, com um trecho envelhecido para 40 h. O candidato, numerado 526, abriu cópias isoladas dela em outro processo:

| Cenário | Estabilidade seguida | Observação acumulada |
|---|---|---|
| Fechamento normal, mesma configuração | Continua com 40 h | 40 h |
| A mesma versão nova é fechada e aberta de novo | Recomeça | 40 h |
| A 525 caiu | Recomeça | 40 h |
| Outros parâmetros | Recomeça em outra coorte | 0 h na coorte nova |
| Em pausa, fecha e abre com outros parâmetros | Termina, com o motivo | 40 h ficam na coorte antiga, 0 h na nova |
| Em pausa, cai e reabre | Termina, com o motivo | 40 h |

No candidato anterior, `af822b9`, os dois últimos casos falhavam. **Portanto a atualização compatível continua elegível para preservar o progresso.** Isso foi provado com cópias e dados fictícios, não no computador do Kauan.

## 5. Entrega por frente

| Item | A. Histórico e validação | B. Saídas e cotações | C. Análise e comparação | D. Memória |
|---|---|---|---|---|
| PR | [23](https://github.com/ozkauan/bnb-intelligence-agent/pull/23) | [24](https://github.com/ozkauan/bnb-intelligence-agent/pull/24) | [18](https://github.com/ozkauan/bnb-intelligence-agent/pull/18), sobre o 23 | [20](https://github.com/ozkauan/bnb-intelligence-agent/pull/20) |
| Commit final | `10c7be2` | `9bae264` | `2b79b3d` | O último do PR 20 |
| Windows no próprio PR | 296.570 verificações, 0 falhas | 294.854 verificações, 0 falhas | 297.577 verificações, 0 falhas | Só documentos |
| Pendente | Medir o crescimento dos registros em uso real | Rodar com a rede real | Repetir as hipóteses em outra sessão | |
| Risco de regressão | Médio: mudou a contagem da validação | Baixo, desligado por padrão | Baixo, consultas a mais desligadas por padrão | Nenhum no programa |
| Impacto na validação | Continua após fechamento normal de até 30 min | Nenhum arquivo de decisão mudou | Dois arquivos de decisão mudaram, com prova de equivalência | Nenhum |
| Desempenho, medido na primeira rodada | 365 dias: 25,2 MB, abre em 1,2 s no Windows, em segundo plano | 0,11 ms da interface por passada | 365 dias: tela em 253 ms, exportação em 439 ms, no Linux | Nenhum |
| Registros antigos | Abrem. Campos novos são opcionais | Nenhum formato muda | Legíveis. R2 e R3 não se somam | Não se aplica |
| Reversão | Voltar à build anterior, que ignora `historico/`. A continuidade da validação ao voltar **não foi testada** | Desligar a opção ou reverter | Voltar à build anterior, que ignora os arquivos novos | Reverter o commit |
| Plugins | Nenhum | Nenhum | Nenhum | Nenhum |

O detalhe de cada frente, com funcionalidades e arquivos, está em `REVISAO-HISTORICO.md`, `REVISAO-PROTECAO-SAIDAS.md`, `REVISAO-EVOLUCAO.md` e `REVISAO-REJEICOES.md`, no [PR 26](https://github.com/ozkauan/bnb-intelligence-agent/tree/f06ad6b).

## 6. Pontos para a revisão final

1. **A retomada** cobre todos os caminhos? Confira [`Enter`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/75-Estabilidade.cs#L112) e [`Beat`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/75-Estabilidade.cs#L165), e a equivalência da contagem com a 525, provada em 300 sequências aleatórias.
2. **A classificação dos arquivos** em [`src/40-Compatibilidade.cs`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/40-Compatibilidade.cs#L18). Um arquivo fora de "decisão" que influencie compras escaparia da prova. Confira `01` e `33`.
3. **O corte das exportações** quando algo falha depois do ZIP pronto: [`KeepPoint`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/99-JanelaNovidades.cs#L46).
4. **A atribuição das rejeições** quando outra carteira recusa o mesmo pool depois: [`RefusedBy`](https://github.com/ozkauan/bnb-intelligence-agent/blob/f06ad6b/src/84-JanelaRejeicoes.cs#L46).
5. **Os limites da comparação** são razoáveis? 20 contratos, 72 h válidas e 3 dias são escolhas, não resultados medidos.
6. **A comparação de decisões** usa entradas fixas. Ela não mede efeito de rede nem de horário.

## 7. Limitações restantes

- **Não testado:** rede real por tempo longo, uso contínuo, queda real de energia e atualização no computador do Kauan.
- **Cota da DEX Screener:** a fonte não informa o que resta. O isolamento foi provado em simulação (3.042 consultas do estudo, nenhuma recusada, e as mesmas 1.041 recusas do programa com e sem ele). Por isso segue desligado.
- **Exportações antigas:** sem a identidade do histórico, a reconstrução nunca é dada como comprovada. O mesmo vale se uma versão futura mudar o formato da tabela. `operacoes.csv` é refeito das carteiras atuais e fica fora da conferência, como o LEIA-ME informa.
- **Rejeições antigas:** não têm os novos campos e servem só como referência geral, exceto pelo motor. Rejeição sem setup não tem estratégia conhecida.
- **Trecho da 525:** só é aproveitado quando os registros dela provam os mesmos parâmetros desde o início. Se a primeira abertura for com outros parâmetros, essas horas não voltam para a soma depois.
- **Relógio:** depois de reiniciar o computador durante a pausa, só parte das alterações do relógio pode ser percebida.
- **Arquivo `.gz`:** a soma vem do final do próprio arquivo. Um dano que preserve esse final só aparece na leitura completa.
- **Defeito conhecido no motor, sem correção:** uma cotação de queda pode ficar incerta por 60, 120 e 300 s enquanto a fonte repetir a cópia antiga (medido em teste). Corrigir muda decisões e exige motor e coorte novos.
- **Tamanho:** o `Agent.cs` reunido tem 1.599.508 bytes, contra 1.201.007 na 525. O limite dos instaladores é 2.097.152.
- **Estimativa:** os registros detalhados enchem 1 GB em 9 a 10 dias.
- **Hipóteses:** os filtros podem descartar oportunidades (13 perdidas em 723 pools, nenhuma potencialmente executável, uma só sessão), e ler o pool na BNB Chain melhoraria as saídas. Nada aqui prova rentabilidade nem autoriza mudar filtro.

## 8. Integração e publicação

1. **PR 23**, depois **PR 18**, depois **PR 24**, em **uma única publicação**. Os conflitos em `src/40` e `src/54` estão resolvidos no PR 26 como referência.
2. No commit final: `Testes.exe --contrato src`, atualizar `src/40-Compatibilidade.cs`, repetir `--decisoes` e a suíte do Windows.
3. **PR 20** a qualquer momento. Só documentos, não publica nada.
4. **Não publicar junto:** os PRs 16, 17, 19 e 22, nem qualquer correção do motor.

**Validação em andamento:** o caminho mais prudente continua sendo terminar as 72 horas seguidas da 525 antes. Se o Kauan preferir publicar antes, precisa fechar a 525 normalmente e abrir a nova em até 30 minutos, com os mesmos parâmetros.

**Decisões do Kauan:** aprovar a integração e a publicação, o momento dela, e se quer ligar os estudos para juntar dados reais. O modelo de validação já foi decidido: dois indicadores separados.
