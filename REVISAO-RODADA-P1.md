# Rodada P1: confiabilidade, multichain e inteligência experimental

30/12/2026. Sobre a [rodada de infraestrutura](REVISAO-INFRAESTRUTURA.md) (PR 37, `aae37fc`), que continua intocada. Paper Mode. **Nada foi mesclado, publicado ou instalado, e nenhum número de build foi dado.** Aguarda revisão independente.

O detalhe de cada frente está no relatório dela, citado na seção 3. Aqui ficam o conjunto, o que foi testado junto e o que precisa de decisão.

## 1. Resumo executivo

- **As sete frentes estão implementadas e integradas**, com 13 opções, todas **desligadas de fábrica**. Nenhum arquivo que decide compra ou venda mudou.
- **As decisões do motor são idênticas às da 527** com as mesmas entradas: 84.076 linhas, com a rodada desligada e com tudo ligado sobre fontes que mentem e caem.
- **Dois defeitos do motor publicado foram confirmados e não corrigidos**, porque a correção muda decisões. O scanner só renova a página de pools novos a cada 180 a 240 s. E uma recusa por excesso de consultas (HTTP 429) recebida pelo scanner cala também o monitor de saídas.
- **Nenhum resultado mostra vantagem.** Os sinais de rug pull quase não ganham da regra "pool com menos de 15 minutos". A base ainda é insuficiente para os nove alvos de aprendizado.
- **O custo atual do Paper Mode é conservador na BNB Chain e irreal nas outras redes.** Em US$ 5, ele cobra 5,96% de ida e volta. A conta experimental dá 2,72% na BNB, 4,60% na Solana e 16,76% na Ethereum. São premissas publicadas, e não transações medidas.
- **Nada rodou com a rede real.** O ambiente de desenvolvimento não alcança as fontes. O primeiro uso de cada opção que consulta a rede precisa ser acompanhado.
- **O código passou de 2 MiB.** A P1 só pode sair depois de a versão de transição do PR 37 estar publicada. O empacotador recusa a ordem contrária.

## 2. PRs e commits

Todos em rascunho. **O PR 46 é o único candidato a merge.** Os outros existem para revisão por assunto e se encerram sem merge.

| Frente | PR | Commit integrado | Relatório |
|---|---|---|---|
| Base e contratos | [38](https://github.com/ozkauan/bnb-intelligence-agent/pull/38) | `accaadb` | [CONTRACTS-P1](docs/memoria/CONTRACTS-P1.md) |
| A, cotações e saídas | [42](https://github.com/ozkauan/bnb-intelligence-agent/pull/42) | `39ab57d` | [Cotações](REVISAO-P1-COTACOES-SAIDAS.md) |
| B, scanner | [40](https://github.com/ozkauan/bnb-intelligence-agent/pull/40) | `b911e42` | [Scanner](REVISAO-P1-SCANNER.md) |
| C, operação e replay | [45](https://github.com/ozkauan/bnb-intelligence-agent/pull/45) | `8e809f5` | [Operações](REVISAO-P1-OPERACOES.md) |
| D, execução | [39](https://github.com/ozkauan/bnb-intelligence-agent/pull/39) | `afbb591` | [Execução](REVISAO-P1-EXECUCAO.md) |
| E, redes | [44](https://github.com/ozkauan/bnb-intelligence-agent/pull/44) | `17b1401` | [Redes](REVISAO-P1-REDES.md) |
| F, forense | [41](https://github.com/ozkauan/bnb-intelligence-agent/pull/41) | `27efc7f` | [Forense](REVISAO-P1-FORENSE.md) |
| G, modelos | [43](https://github.com/ozkauan/bnb-intelligence-agent/pull/43) | `dfee64b` | [Aprendizado](REVISAO-P1-APRENDIZADO.md) |
| **H, conjunto** | [**46**](https://github.com/ozkauan/bnb-intelligence-agent/pull/46) | `claude/project-thread-pjmxhh` | Este documento |

## 3. Implementações por frente

| Frente | O que passou a existir | O que não faz |
|---|---|---|
| A | Vigia das cotações das posições, com p50, p95 e p99 por fonte, períodos sem preço confiável e troca de pool. Conferência de candles. Leitura do pool na BNB Chain. Filas separadas para saídas, prontas e sem uso | Não vende, não troca a fonte do motor |
| B | Medição do scanner atual e um scanner candidato em Shadow, com fila por prioridade, criação lida na cadeia e reavaliação de recusados | Não entrega nenhum token ao agente |
| C | Janela **Investigar operação**: linha do tempo, regras da entrada, caixa, causas, comparações e replay que esconde o futuro. ZIP individual | Não muda nada. A janela funciona mesmo com a opção desligada |
| D | Segundo cálculo de cada operação, com a diferença separada em sete partes, 5 mercados, 12 cenários e risco somado das carteiras | Não muda saldo nem custo do motor |
| E | Observação separada de BNB Chain, Solana e Ethereum, com cota, arquivos e falhas próprios | Não compra, não usa os filtros da BNB |
| F | Livro de casos, 17 avisos, família de código, reputação puxada para a média, risco no tempo e casos parecidos, com a precisão de cada um medida | Não bloqueia nem vende |
| G | Treino fora do motor, modelos simples com calibração e abstenção, previsões em Shadow e relatório de prontidão | Nenhum modelo decide, muda parâmetro ou é promovido |
| H | Contratos, cota única das consultas web, testes conjuntos com fontes hostis, abas em duas linhas e o teste da P1 pelo atualizador de verdade | |

**Estudos do Duet.** Os ZIPs originais não estão no projeto. Todas as frentes usaram só o PDF da revisão, como lista de perguntas, e nenhum protótipo foi copiado. O que cada estudo rendeu está no relatório da frente.

## 4. Defeitos confirmados e refutados

**No programa publicado, confirmados**

| Defeito | Evidência | Situação |
|---|---|---|
| A página de pools novos só é baixada a cada 180 a 240 s, com ciclo de 30 s | Código do próprio scanner em teste, e os registros de 8 sessões da 521 | **Espera autorização.** Muda o que o agente vê, então pede coorte nova |
| Um 429 recebido pelo scanner cala o monitor de saídas. Com espera de 300 s, a detecção de uma queda vai a 283 s no p95 | Programa real contra servidor simulado. Em 26 h de uso real não houve nenhum 429 dessa fonte | **Espera autorização.** Solução pronta e sem uso |
| Candle com casas decimais erradas distorce a estrutura do gráfico | Dado simulado. Nenhum caso real conhecido | **Espera autorização.** Hoje só anota |
| O motor pede até 6 consultas por minuto à GeckoTerminal, e a cota sem chave é de cerca de 5 | Sem sinal de dano. (Corrigido na P1.1: aqui dizia "causa provável de 79 recusas", e 78 delas vieram de uma build antiga, sem limitador.) | O limite fica como está |
| Identidade da Solana perdia maiúsculas e podia unir dois ativos | Teste de identidade. Nenhum dado afetado | Corrigido |
| O acesso web dos estudos passava da cota e ignorava uma forma de `Retry-After` | Testes de acesso | Corrigido, só nos estudos |

**Na integração, só entre as frentes**

| Defeito | Correção |
|---|---|
| A aba Experimentos não era alcançável em 1366 × 768 | As abas passam para uma segunda linha quando não cabem |
| Falhas das fontes dos estudos entravam na história de uma operação do agente | A janela ignora o que é de estudo |
| Duas frentes criaram uma classe com o mesmo nome | Renomeada |
| A medida de consumo caía quando um arquivo era trocado no meio | O tamanho agora vem da própria listagem. Só teste |
| Um teste da quarentena, da P0, falhava quando a máquina demorava mais de 0,3 s | O minuto do primeiro ponto passa a ser ignorado abaixo de 0,1, como os outros tempos de demora. Erro de 12 s ainda reprova. Só teste |
| Dois grupos do teste do atualizador punham a P1 no canal de 2 MiB | Usam a versão do PR 37 como transição, que é o caminho real |

**Refutados**

- Demora de 539,2 s para perceber uma queda (estudo 27 do Duet): no arranjo atual, o p95 simulado é 41 s, ou 56 s com 30% das consultas perdidas.
- Acelerar o ciclo do scanner resolveria a descoberta tardia.
- Demora do programa como causa das perdas além do stop, nos casos lidos. A queda já veio maior que o limite no conteúdo recebido.
- Volume com cara de artificial, ou queda abrupta de liquidez, avisando antes do colapso.
- O mesmo custo serviria para todas as redes.

## 5. Evidências e testes reproduzíveis

| Teste | O que prova |
|---|---|
| `Testes.exe`, ou `--parte 1/3` a `3/3` | Suíte completa. No Windows, a cada push do PR |
| `--so "p1 "` | Só os grupos da rodada |
| `--decisoes saida.txt` e `--decisoes-estudos saida.txt` | Decisões iguais às da 527 |
| `--consumo 60` | Tela, memória e disco com tudo desligado, como entregue e tudo ligado |
| `--so "p1 conjunto"` | As sete frentes juntas: falhas, disco, reinício, relógio, uma rede fora, limite de 5 GB e telas |
| `tests/atualizador/Testar.ps1 -Grupo p1` | 527, transição, P1, queda e volta, com o atualizador de verdade |
| `--cotacoes pasta 1000`, `--descoberta sessão`, `--forense sessão saída data` | Refazem as medidas das frentes A, B e F |

| Resultado do conjunto | Onde rodou | Situação |
|---|---|---|
| Suíte completa, em três partes, e autoteste | Windows | O número de verificações do commit final está na descrição do [PR 46](https://github.com/ozkauan/bnb-intelligence-agent/pull/46) |
| Atualizador, dez grupos | Windows | Idem. O grupo da P1 passou com 88 verificações |
| Decisões, desligada e com tudo ligado | Linux e Windows | 84.076 linhas idênticas às da 527 |
| Grupos `p1`, com as sete frentes juntas | Linux | Todos aprovados |

As sete frentes também rodaram a suíte sozinhas, cada uma no próprio PR.

**Falhas simuladas em conjunto:** rede fora, resposta atrasada, resposta contraditória, página de erro no lugar de dados, limite de consultas, relógio errado, disco recusado e programa encerrado no meio. Em todas, o motor segue igual e o estudo registra o que faltou.

## 6. Comparação com a referência

| Item | 527 | P1 |
|---|---|---|
| Decisões com entradas fixas | 84.076 linhas | Idênticas, desligada e ligada |
| Hash da parte que decide | `10463bed6ef8e08c` | O mesmo |
| Hash da parte que valida | `18823eeb06489e39` | O mesmo |
| Coorte e 72 horas | V7.4 | A mesma. A observação acumulada continua |
| Entrada, stops, alvos, limites e perfis | | Os mesmos |
| Código reunido | 2.022.905 bytes | 2.560.978 bytes. Compactado, 821.925 |

A entrada de US$ 5, as carteiras, o saldo, o limite de 5 GB dos registros e as posições foram conferidos um a um na passagem entre versões, com dados fictícios.

## 7. Resultados de execução e custos

Ida e volta com preço parado, sem imposto, em pool de US$ 50 mil. É a conta experimental, com premissas publicadas.

| Entrada | Agente hoje | BNB V2 | Solana | Ethereum V2 |
|---:|---:|---:|---:|---:|
| US$ 5 | 5,96% | 2,72% | 4,60% | 16,76% |
| US$ 100 | 4,43% | 3,25% | 5,17% | 4,04% |
| US$ 1.000 | 10,62% | 9,61% | 11,32% | 9,76% |

- Com um terminal que cobra 1% por lado, o custo na BNB em US$ 5 volta a 4,66%.
- **Três carteiras de US$ 100 no mesmo pool** pagam 4,75% em média, e não 3,25%. A última da fila paga 6,24%. (Corrigido na P1.1: aqui dizia que cada uma pagava 6,24%.) O motor trata cada carteira sozinha.
- Rede cheia e uma tentativa perdida por lado levam US$ 5 a 13,98%.
- Custo menor não é vantagem. A amostra real com custos gravados é de três operações.

A tabela completa, com 1.440 linhas, sai pelo teste descrito no [relatório](REVISAO-P1-EXECUCAO.md).

## 8. Cobertura das três redes

Medida só com um mercado inventado, por 26 horas simuladas e 114 mercados por rede.

| | BNB Chain | Solana | Ethereum |
|---|---:|---:|---:|
| Consultas web por hora | 92 | 178 | 206 |
| Disco por dia | 8,7 MB | 9,4 MB | 9,3 MB |
| Limite por rede | 60 MB e 6.000 consultas por dia | igual | igual |

- Uma rede fora do ar por uma hora não tirou leituras das outras. A cota é repartida, e a do agente fica reservada.
- **Não se sabe a cobertura real.** A amostra é de projetos divulgados na DEX Screener, com uma só fonte de preço e sem prova de saída.
- Nenhuma comparação de rentabilidade entre redes é possível hoje.

## 9. Estado do aprendizado

**Insuficiente nos nove alvos** (colapso, saída utilizável e medição, em 30, 60 e 120 minutos).

| Mínimo | Existe | Exigido |
|---|---:|---:|
| Dias diferentes | 2 | 14 |
| Amostras com criador, financiador ou família conhecidos | 0% | 50% |
| Respostas conhecidas para saída utilizável | 26% a 30% | 50% |

- Os modelos de colapso erraram menos que a regra de um corte em uma sessão. É exploratório, e o teste reservado **não foi aberto**.
- Na frente F, 96% dos pools com menos de 15 minutos e fim conhecido esvaziaram em duas horas. Os melhores sinais chegam a 99% ou 100%, em poucos grupos independentes. Nenhum justifica bloqueio.
- As frentes F e G leram as mesmas sessões da 521. **Uma não confirma a outra.**

## 10. Consumo de recursos

Uma hora simulada de uso no Linux (`--consumo 60`), com as sete frentes, sem posições abertas:

| Modo | Tela, média por ciclo | Tela, pior ciclo | CPU | Memória a mais | Disco |
|---|---:|---:|---:|---:|---:|
| Tudo desligado | 2,34 ms | 131 ms | 1,8 s | 0,7 MB | 3 KB |
| Como entregue | 2,30 ms | 80 ms | 1,9 s | nenhuma | 186 KB |
| Tudo ligado | 3,71 ms | 113 ms | 3,3 s | 1,0 MB | 237 KB |

- Ligar tudo custa 1,4 ms por ciclo. O pior ciclo já existia com tudo desligado, e nenhum estudo passou de 3 ms por aviso recebido.
- No uso contínuo, o que pesa é o estudo cheio, medido em cada frente: 45 MB de memória na F, 16 MB na E e 4 MB na D.
- O processador e a tela do Windows real não foram medidos com dias de uso.

| Limite de disco | |
|---|---|
| Cotações, scanner, execução | 50 MB cada |
| Operações, forense, modelos | 100 MB cada |
| Redes | 60 MB cada, 180 MB no total |

Tudo ligado e cheio soma cerca de 630 MB, além do que os estudos da P0 já podem ocupar. Os testes com o limite dos registros em 5 GB mostram que a rodada não altera esse valor.

**Consultas.** Todas as novas passam por um só controle, que mede o que o agente usou no último minuto e guarda uma reserva para ele. Uma recusa da fonte vale para todos os estudos.

## 11. Compatibilidade com o atualizador

Testado no Windows com o atualizador distribuído, chave de teste e servidor local.

1. A P1 **é recusada** pelo empacotador enquanto a versão do canal antigo não trouxer o atualizador novo. O canal não muda.
2. Da 527, o atualizador antigo chega à transição, mesmo com a P1 já no canal novo.
3. Depois da troca do atualizador, a P1 é instalada, compilada e aprovada no autoteste.
4. Com todos os estudos ligados e uma queda no meio, carteira, posições, operações, coorte e limite de 5 GB continuam iguais.
5. `Restaurar-versao.cmd` volta à transição e não reinstala a P1. A transição e a 527 leem os dados que passaram por ela.

As 40 horas seguidas do teste foram aceitas pela P1 como a mesma sequência. Um reinício do programa pode interromper as 72 horas seguidas, pelas mesmas regras de antes. A observação acumulada não se perde.

## 12. Riscos e limitações

1. **Nenhuma consulta nova rodou na rede real.** Formatos e limites vêm de documentação.
2. As simulações põem a queda dentro da falha. Medem o pior momento, e não a frequência.
3. As medidas com dados reais são de sessões da 521, de poucos dias e do mesmo computador. As frentes que as usaram dividem a mesma amostra.
4. Família de código, criador, financiador e carteiras em comum só têm testes com dados inventados.
5. Os testes no computador do Kauan, com antivírus e disco reais, não foram feitos.
6. O autoteste precisa continuar abaixo de 20 s enquanto houver atualizador antigo. No Windows de teste, a P1 levou cerca de 3 s.
7. Treze opções são muitas para ligar de uma vez. Ligar tudo no primeiro dia impede saber qual causou um problema.

## 13. Procedimento de ativação gradual

Só depois da revisão, da publicação da transição e da autorização da P1.

| Passo | O que ligar | O que olhar antes de seguir |
|---|---|---|
| 0 | Exportar o diagnóstico e copiar a pasta de dados. Instalar com tudo desligado, por um dia | Saldo, posições, limite de 5 GB e coorte iguais |
| 1 | As que **não consultam a rede**: Qualidade das cotações, Medição do scanner, Diagnóstico de cada operação, Execução simulada, Sinais forenses | Tela sem travar e disco dentro do limite, por dois dias |
| 2 | Acesso experimental à BNB Chain, depois Famílias de contratos e Reservas do pool | Falhas por fonte e consultas do agente sem recusa, por dois dias |
| 3 | Outras fontes de preço para posições, depois Scanner experimental | Três dias e 300 pools comparáveis |
| 4 | Uma rede por vez: BNB Chain, Solana, Ethereum, um dia cada | Leituras com preço e motivo das ausências |
| 5 | Modelos em observação, só depois de 14 dias de coleta e do relatório de prontidão | Nada muda no motor |

Qualquer mudança no motor que saia daí é outra versão, com autorização e coorte próprias.

## 14. Procedimento de reversão

| Situação | O que fazer |
|---|---|
| Uma opção com problema | Desligar em **Configurações**. O estudo para na hora, e os dados ficam |
| Disco cheio | Desligar o estudo. A pasta dele em `estudos-cadeia/` pode ser apagada com o programa fechado, sem tocar nas carteiras |
| Versão com defeito | Fechar o programa e executar `Restaurar-versao.cmd`. As versões anteriores ignoram as pastas novas |
| Antes do merge | Fechar o PR 46. Nada chegou à `main` |
| Depois de publicada | Novo PR com número maior que reverta a P1, como em [RECOVERY](docs/memoria/RECOVERY.md) |

## 15. Pendências para revisão independente

**Pontos que merecem mais atenção do ChatGPT**

1. O isolamento: `src/200` e `src/201`, os ouvintes de registros e se algum caminho leva um estudo ao motor.
2. O controle de consultas em `src/201` e a reserva do agente.
3. O replay da frente C: se algo posterior ao instante escolhido aparece na tela ou no ZIP.
4. As premissas de custo da frente D, principalmente gas da BNB Chain e taxa do terminal.
5. As divisões no tempo das frentes F e G, e a contagem de grupos independentes.
6. O grupo `p1` do atualizador e a troca feita nos dois grupos antigos.

**Decisões do Kauan**

| Decisão | Efeito | Recomendação |
|---|---|---|
| Publicar antes a transição, PR 37 | Sem ela a P1 não pode sair | Primeiro passo |
| Filas separadas para o monitor de saídas | Motor novo, coorte nova | A de melhor retorno e menor risco |
| Renovação da página de pools novos, em `src/14` | O agente vê outros tokens. Coorte nova | Junto da anterior, na mesma coorte |
| Limite do motor na GeckoTerminal, de 6 para 5 | Menos consultas | Retirada na P1.1: o motivo não se confirmou, e a renovação corrigida não aumenta o uso |
| Ignorar candle com unidade errada | Muda a análise do gráfico | Depois de medir com o estudo ligado |
| BNB Chain como segunda origem para as saídas | Muda vendas | Só depois de dados reais |
| Ordem de ativação | Nenhum no motor | Seção 13 |
