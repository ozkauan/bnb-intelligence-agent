# Rodada estrutural: relatório consolidado para revisão independente

27/12/2026. Base: `main` na build 525 (`0120187`, motor V7.4). Só Paper Mode. **Nada foi mesclado, publicado nem instalado.** Escrito pelo Claude, que também escreveu o código. Não houve revisor independente até aqui.

Cada afirmação abaixo diz se foi **medida**, **estimada** ou se é **hipótese**. Os dados dos testes do repositório são fictícios. Só os totais das hipóteses do Shadow vêm de um diagnóstico real da build 521, sem valores nem horários de operações.

## 1. Conclusão

- As quatro frentes funcionam juntas no [PR 26](https://github.com/ozkauan/bnb-intelligence-agent/pull/26), commit `af822b9`. Ele serve só para teste e **não deve ser mesclado**.
- **Medido:** com as quatro juntas, as decisões do motor são idênticas às da 525 nas 84.076 linhas comparadas. A comparação e a rodada do Linux foram feitas em `2ac401e`. Depois disso só mudaram testes, o workflow e a forma como o estudo das saídas usa threads, e a identificação do código de decisão continua a mesma (`e40193a7311eaaef`).
- **Medido:** no Linux, 144 grupos, 297.020 verificações, 0 falhas. No Windows, no commit final: 147 grupos, **297.869 verificações, 0 falhas** ([rodada](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52200612788)).
- **Não medido:** rede real, uso contínuo, computador do Kauan e a atualização de verdade da 525 para uma versão nova.
- **Recomendação:** revisar os pontos da seção 4 antes de qualquer merge. Depois, juntar PR 23, PR 18 e PR 24, nesta ordem, em **uma única publicação**. O PR 20 só tem documentos e não publica nada.

## 2. Entrega por frente

| Item | A. Histórico e validação | B. Saídas e cotações | C. Análise e comparação | D. Memória |
|---|---|---|---|---|
| 1. PR | [23](https://github.com/ozkauan/bnb-intelligence-agent/pull/23) | [24](https://github.com/ozkauan/bnb-intelligence-agent/pull/24) | [18](https://github.com/ozkauan/bnb-intelligence-agent/pull/18), sobre o 23 | [20](https://github.com/ozkauan/bnb-intelligence-agent/pull/20) |
| 2. Commit final | `cb3d557` | `0479300` | `27882c4` | O último do PR 20 |
| 3. Implementado | Histórico mensal encadeado, marcadores de versão, coortes, pausa em atualização compatível, tela Histórico, exportações com corte, auditorias, importação de pacotes antigos | Detecção de cópia congelada, divergência persistente e nó atrasado, confirmação do pool, placar de cinco políticas de saída | Rejeições R3, comparação de build, motor, estratégia e coorte, relatório de evolução, indicador de tamanho da entrada | AGENTS, CLAUDE, 14 documentos de memória, roadmap, recuperação, privacidade |
| 4. Pendente | Medir o crescimento dos registros em uso real | Rodar com a rede real. Impacto e retirada em pools V3 ficam "ND". Sem terceira fonte independente | Repetir as hipóteses em outra sessão. Tempo de reação das saídas não é registrado pelo programa | Atualizar depois da decisão do Kauan |
| 5. Arquivos | 25, com 9 novos em `src/` | 8, com 2 novos em `src/` | 22 além do PR 23, com 6 novos em `src/` | 20, nenhum em `src/` |
| 6. Testes (medido) | Windows: 296.334 verificações, 0 falhas | Windows: 294.836 verificações, 0 falhas | Windows: 297.260 verificações, 0 falhas | Links e varredura de privacidade |
| 7. Limitações | Decisões e cotações só em resumo por hora no histórico permanente | Quedas simuladas. Impacto estimado não prova execução | Uma única sessão real, com regras escritas depois de vê-la | Depende de cada PR atualizar o documento do seu assunto |
| 8. Risco de regressão | Médio: mudou a contagem da validação (`src/75`) | Baixo desligado, que é o padrão | Baixo no motor, médio na rede: o acompanhamento leve está sempre ligado | Nenhum no programa |
| 9. Validação | Coorte continua após fechamento normal de até 30 min | Nenhum arquivo de decisão mudou | Dois arquivos de decisão mudaram, com prova de equivalência | Nenhum |
| 10. Desempenho (medido) | 365 dias: 25,2 MB, abre em 1,2 s no Windows, em segundo plano | 0,11 ms da interface por passada no Windows, com servidor local | 365 dias: tela em 253 ms, exportação em 439 ms, mais 5,5 MB, no Linux | Nenhum |
| 11. Registros antigos | Lidos como antes. Campos novos opcionais | Nenhum formato muda | Legíveis. R2 e R3 não se somam | Não se aplica |
| 12. Reversão | Voltar à build anterior, que ignora `historico/`. A continuidade da validação ao voltar **não foi testada** | Desligar a opção ou reverter o PR | Voltar à build anterior, que ignora os dois arquivos novos | Reverter o commit |
| 13. Plugins | Nenhum | Nenhum | Nenhum | Nenhum |

O servidor de linguagem C# não existe no ambiente usado. Nenhuma dependência nova foi acrescentada.

Detalhes no código de cada PR: `REVISAO-HISTORICO.md`, `REVISAO-PROTECAO-SAIDAS.md`, `REVISAO-EVOLUCAO.md` e `REVISAO-REJEICOES.md`, todos também no [PR 26](https://github.com/ozkauan/bnb-intelligence-agent/tree/af822b9).

## 3. O que é medido, estimado e hipótese

**Medido**

- Decisões iguais: 12.000 tokens fictícios em 4 carteiras e 1.954 operações. Repita com `Testes.exe --decisoes` na 525 e no PR 26.
- Contagem da validação igual à da 525 em 300 sequências aleatórias com o relógio certo.
- Uma cotação de queda pode ficar incerta por 60, 120 e 300 s, enquanto a fonte repetir a cópia antiga. **O defeito existe na 525 e não foi corrigido no motor**, porque corrigir muda decisões.
- Tamanho do `Agent.cs` reunido: 1.541.838 bytes, contra 1.201.007 na 525. O limite dos instaladores é 2.097.152.

**Estimado**

- Os registros detalhados enchem 1 GB em 9 a 10 dias. No limite param de ser gravados, e a lacuna é anotada. Nada é apagado.
- Em queda de 50% em 10 s, a venda simulada sai em 25,9 s de mediana. Com leitura do pool na BNB Chain a cada passada, 3,4 s. É simulação, não execução.

**Defeitos achados só com tudo junto**

- Um teste de tempo da frente B falhou uma vez no Windows, por falta de threads livres no próprio teste. Foi corrigido em `0479300` sem mudar o limite exigido. De quebra, o estudo deixou de usar as threads do monitor.
- A suíte passou do tempo do workflow. Nenhum teste foi retirado; só o limite aumentou, no PR 26.
- Um teste de tela da frente A dependia do monitor da máquina. Foi corrigido em `cb3d557`.

**Hipótese**

- Os filtros atuais podem descartar oportunidades: 13 perdidas em 723 pools, nenhuma potencialmente executável, em uma só sessão. Não autoriza mudar filtro.
- Ler o pool na BNB Chain melhoraria as saídas reais.
- Nenhum resultado aqui prova rentabilidade.

## 4. Pontos que merecem auditoria

Os links apontam para o código das quatro frentes juntas.

| # | Pergunta | Onde |
|---|---|---|
| 1 | A nova contagem só prolonga a validação quando deve? A pausa de 30 min pode esconder uma falha? A equivalência não cobre o caso sem leitura dos serviços, que o programa não produz | [`Enter`](https://github.com/ozkauan/bnb-intelligence-agent/blob/af822b9/src/75-Estabilidade.cs#L103), [`Beat`](https://github.com/ozkauan/bnb-intelligence-agent/blob/af822b9/src/75-Estabilidade.cs#L123) |
| 2 | A classificação dos arquivos está certa? Um arquivo fora de "decisão" que influencie compras escaparia da prova. Confira `01` e `33` | [`src/40-Compatibilidade.cs`](https://github.com/ozkauan/bnb-intelligence-agent/blob/af822b9/src/40-Compatibilidade.cs#L18) |
| 3 | As identificações da 524 e da 525 e as duas provas estão corretas? Na revisão interna, a frente C havia trocado as antigas por engano, o que dispensava a prova. Foi corrigido em `db8eaab`, com teste | [`Proofs`](https://github.com/ozkauan/bnb-intelligence-agent/blob/af822b9/src/40-Compatibilidade.cs#L34) |
| 4 | O acompanhamento leve das rejeições divide a cota gratuita da DEX Screener com as posições. Ele cede em erro 429 e em falha do monitor, mas se a consulta dele atingir o limite, a pausa vale para todos. **A comparação de decisões usa entradas fixas e não mede esse efeito** | [`CensusYields` e `FollowCensus`](https://github.com/ozkauan/bnb-intelligence-agent/blob/af822b9/src/84-JanelaRejeicoes.cs#L64) |
| 5 | A primeira abertura depois da 525 lê a versão anterior nos registros dela. Só foi testada com dados fictícios | [`HistoryOpen`](https://github.com/ozkauan/bnb-intelligence-agent/blob/af822b9/src/18-JanelaHistorico.cs#L142) |
| 6 | Uma queda de energia pode perder ou duplicar um evento do histórico? Foi simulada cortando arquivos | [`Append`](https://github.com/ozkauan/bnb-intelligence-agent/blob/af822b9/src/18-Historico.cs#L68), [`Load`](https://github.com/ozkauan/bnb-intelligence-agent/blob/af822b9/src/18-Historico.cs#L115) |
| 7 | A importação pode misturar carteiras ou duplicar operações parecidas? | [`Reconcile` e `Apply`](https://github.com/ozkauan/bnb-intelligence-agent/blob/af822b9/src/18-ImportacaoHistorico.cs#L100) |
| 8 | O estudo das saídas está mesmo isolado das ordens? Ele escuta as cotações por um gancho em `src/01` e, ligado, faz até 60 consultas por minuto | [`StudyExits`](https://github.com/ozkauan/bnb-intelligence-agent/blob/af822b9/src/69-ProtecaoSaidas.cs#L209), [`Judge`](https://github.com/ozkauan/bnb-intelligence-agent/blob/af822b9/src/69-ProtecaoSaidas.cs#L72) |
| 9 | Os limites de 20 contratos e 3 dias e os intervalos bastam para dizer "melhorou"? Amostras pequenas e muito desiguais tornam o intervalo aproximado | [`Compare` e `Judge`](https://github.com/ozkauan/bnb-intelligence-agent/blob/af822b9/src/99-Evolucao.cs#L124) |
| 10 | As classes de rejeição usam só o que se sabia na hora? | [`Judge`](https://github.com/ozkauan/bnb-intelligence-agent/blob/af822b9/src/83-Rejeicoes.cs#L126) |

## 5. Ordem de integração e publicação

1. **PR 23**, que define os contratos de dados.
2. **PR 18**, que depende do 23.
3. **PR 24**. Há conflitos pequenos com os anteriores em `src/54` e `src/40`, já resolvidos no PR 26 como referência.
4. Levar o limite de tempo de `.github/workflows/verificar.yml` do PR 26. A suíte somada leva cerca de 18 minutos, e o limite atual, de 18, corta o último grupo. Quase metade é um só teste, o do vídeo com som.
5. Rodar `Testes.exe --contrato src`, atualizar a prova em `src/40-Compatibilidade.cs`, repetir `--decisoes` e a suíte do Windows no commit final.
6. **PR 20** a qualquer momento.

**O que pode sair junto:** 23, 18 e 24, em uma só versão. Pelas regras do PR 23, as decisões são as mesmas da 525, então a coorte e as 72 horas em andamento devem continuar se o programa for fechado normalmente e reaberto em até 30 minutos. Isso foi testado com dados fictícios, **nunca em uma atualização real**.

**O que é mais prudente:** se a prioridade for não arriscar a validação, terminar as 72 horas da 525 antes de publicar. Se o Kauan preferir separar os riscos, o PR 23 pode sair sozinho. O PR 18 é o único com consultas novas ligadas por padrão. Cada publicação extra é mais uma interrupção.

**Não publicar junto:** os PRs 16, 17, 19 e 22, que são de outra rodada, e qualquer correção do motor para a cotação incerta, que exige motor e coorte novos.

## 6. Decisões que são do Kauan

- Autorizar ou não a integração e a publicação, depois da revisão.
- Manter 72 horas seguidas, como está, ou aceitar 72 horas acumuladas na mesma coorte.
- Ligar o estudo das saídas para juntar dados reais.
