# Relatório consolidado da integração: builds 522, 523 e 524

27/12/2026. Somente simulação (paper trading). Resposta à segunda revisão do ChatGPT, sobre o PR 15, e aos diagnósticos da 521. A resposta à primeira revisão está na seção 10.

**Terceira rodada (terceira operação e diagnóstico de 10 horas):** dois defeitos impediam publicar a 524 e foram corrigidos: o programa confiava no relógio do computador, que estava cerca de 3 minutos atrasado, e o ZIP exportado podia misturar dois instantes. A terceira operação não mostrou regressão. Detalhes na [seção 11](#11-terceira-rodada-relógio-exportação-e-terceira-operação). Onde ela difere das outras, vale a seção 11.

**Segunda rodada:** os dois defeitos apontados na quarentena e o dos estudos sociais foram **confirmados** e corrigidos. O travamento de 5,4 segundos vinha da exportação do diagnóstico e foi corrigido. As operações da 521 foram reconstruídas com o mesmo resultado.

**Recomendação:** encerrar a 521 antes das 72 horas e começar a contagem completa na 524, depois da revisão do ChatGPT e da autorização do Kauan. **A validação de 72 horas da 521 não foi concluída** e não deve ser contada como aprovada. Os motivos estão na seção 8.

Horários, valores em dólar e identificação das sessões do Kauan ficam fora deste arquivo, por decisão dele. O detalhe está nos arquivos do projeto.

Nada foi publicado nem mesclado na `main`. A instalação do Kauan não foi tocada. Stops, alvos, valores de entrada, limites, perfis, estratégias, bloqueios e a regra GoPlus contra RPC não mudaram. O J7 e o envio externo de diagnósticos continuam desligados.

## 1. O que revisar

| PR | Conteúdo | Situação |
|---|---|---|
| [15](https://github.com/ozkauan/bnb-intelligence-agent/pull/15) | Integração 522, 523 e 524, com as correções deste relatório | Rascunho, código em `a4c3482` |
| [16](https://github.com/ozkauan/bnb-intelligence-agent/pull/16) | Frente B: custos e tamanho das entradas no laboratório | Separado, sobre o PR 15 |
| [17](https://github.com/ozkauan/bnb-intelligence-agent/pull/17) | Frente B: tokens concorrentes e imitadores | Separado, sobre o PR 15 |
| [18](https://github.com/ozkauan/bnb-intelligence-agent/pull/18) | Frente B: qualidade das rejeições no Shadow | Separado, sobre o PR 15 |

A reconstrução das operações tem relatório próprio: [REVISAO-OPERACOES-521.md](REVISAO-OPERACOES-521.md).

## 2. Resumo por ponto

| Ponto | Veredito | Impacto nas operações da 521 | Correção |
|---|---|---|---|
| Quarentena libera com conteúdo congelado | **Confirmado** | Nenhum: a 521 não tem quarentena | Conteúdo congelado não prova nada, em nenhuma fase |
| Cópia depois de 30 s conta como observação | **Confirmado** | Nenhum, pelo mesmo motivo | Cópia só conta em pool sem negociação e com outra prova da BNB Chain |
| Estudos sociais atualizados sem consulta | **Confirmado** | Nenhum: só pesquisa | Só o estudo consultado é atualizado |
| 22 erros −32602 no `eth_getLogs` | **Confirmado**. Causa muito provável: nó atrasado | Ver seção 11.4 | Nova tentativa e motivo gravado |
| Resumo dizia "0 falhas" de RPC | **Confirmado** | Nenhum | Tipos de resposta separados |
| Falha simultânea de várias fontes | **Confirmado**: queda de rede ou DNS local | Nenhum: sem posição aberta | Classificação própria para DNS |
| Atraso de 5.365 ms na tela | **Confirmado**: exportação na thread da tela | Nenhum: sem posição aberta | Exportação fora da tela e registro da causa |
| Duas operações da 521 | Reproduzidas com o mesmo resultado | Ver seção 6 | Testes permanentes |

## 3. Quarentena de liquidez

**Causa raiz.** Na saída da quarentena, `!InQuarantine(key)` era testado antes de `t.Frozen`, e por isso uma resposta congelada encerrava uma suspeita inicial. Além disso, `RepeatSeconds=30` fazia a mesma resposta contar de novo a cada 30 segundos. Três cópias, em 0, 31 e 62 segundos, bastavam.

**Comportamento que está no código agora:**

| Situação | O que acontece |
|---|---|
| Conteúdo congelado | Não prova nada em nenhuma fase. Fica gravado com a posição, também depois de reiniciar, até a fonte mostrar outro |
| Resposta de cache gerada antes do último alarme | Ignorada |
| Mesmo conteúdo já conhecido antes do alarme, vindo de outro endereço | Ignorado nos primeiros 60 segundos |
| Suspeita com menos de 30 minutos | Uma leitura atual e não congelada encerra |
| Em quarentena | Três observações, com pelo menos 10 segundos entre a primeira e a última, e saldo do pool lido na BNB Chain há até 60 segundos |
| O que conta como observação | Conteúdo que ainda não apareceu nesse retorno |
| Pool sem volume nem negociações | O mesmo conteúdo conta depois de 30 segundos, se houver outra prova da BNB Chain, lida depois da observação anterior e em outro bloco |
| Resposta vazia, queda ou intervalo acima de 60 segundos | A contagem recomeça |

Assim ficam separadas três coisas: atividade nova, consulta nova e evidência independente. Uma consulta nova com o mesmo conteúdo não é atividade nem evidência.

**Testes:** `524 revisao quarentena`, 53 verificações, cobre todos os cenários pedidos. Os defeitos foram recolocados um a um, e os testes falharam em cada um deles.

**Limite:** um pool parado sai mais devagar da quarentena e depende do RPC. Se o RPC faltar, ele continua isolado.

## 4. Estudos sociais

**Causa raiz.** `AdvanceSocial` escolhia alguns contratos para consultar, mas depois atualizava todos os estudos pendentes. Um estudo não consultado recebia a hora de uma tentativa que não houve.

**Correção.** Só os estudos do contrato consultado são atualizados. Estudos do mesmo contrato dividem a mesma resposta, e os completos são pulados. Uma falha da fonte é contada à parte, na coluna nova `consultas_sem_resposta`.

**Testes:** `524 revisao estudos sociais`, 14 verificações. **Limite:** o J7 real nunca foi conectado.

## 5. APIs, RPC e estabilidade

### Quantas decisões foram afetadas

Cinco registros de decisão no primeiro diagnóstico, todos do GMC, depois de a operação dele já ter terminado e sem setup válido. O segundo diagnóstico trouxe um caso que podia ter atrasado uma entrada, descrito na seção 11.4. O arquivo grava mudanças de estado e uma atualização a cada 5 minutos, e um efeito mais curto que isso pode não aparecer.

### O que aconteceu

| Evento | Causa | Certeza |
|---|---|---|
| 22 `eth_getLogs` com −32602 | O nó que respondeu ainda não tinha o bloco que outro nó acabara de informar. As consultas recusadas têm o mesmo formato e intervalo das 179 que passaram | Muito provável. A 521 não gravou a mensagem do erro |
| 3 lotes parciais de RPC | Uma leitura de bytecode sem resposta, em 534 lotes | Confirmado. Nenhuma decisão final dependeu delas |
| 6 falhas de nome, 1 timeout da DEX e 1 da GoPlus | Queda de rede ou DNS no computador | Confirmado pelo horário comum entre fontes diferentes |
| 52 respostas da GoPlus sem campos de segurança | A GoPlus ainda não tinha dados de 36 contratos | Confirmado. O bloqueio é a regra de segurança |
| 2 respostas da GoPlus sem análise | O mesmo, com a resposta vazia | Confirmado |

"Permissões não verificadas" foi o motivo final de 822 registros de 225 contratos. Não é falha: sem dado de segurança o agente não compra, e isso continua.

**Por que o resumo dizia "0 falhas":** um erro devolvido pelo nó era classificado como "conteúdo insuficiente", e um lote parcial, como "vazia". Agora os tipos são separados, entre eles resposta válida sem eventos, erro de parâmetros, erro do provedor, limite de requisições e falha de DNS. O relatório de estabilidade mostra a contagem por hora.

**Nova tentativa:** só quando a mensagem indica nó atrasado, até três vezes, com 0,7 segundo de espera e o mesmo intervalo de blocos. `rpc_issues.csv` passa a gravar método, código e mensagem.

### Uso medido e limites gratuitos

Trecho validado de 8 h 59 min, só chamadas que saíram pela rede:

| Fonte | Média por minuto | Pico por minuto | Limite gratuito encontrado | Folga |
|---|---|---|---|---|
| DEX Screener | 18,7 | 34 | 300 por minuto em `tokens` e `pairs` ([1]) | Grande |
| GeckoTerminal | 1,0 | 4 | Cerca de 5 por minuto, por IP, variável ([2]) | **Pequena** |
| GoPlus | 1,3 | 7 | Limite sem chave não confirmado em fonte oficial | Desconhecida |
| Honeypot.is | 0,8 | 6 | Não pesquisado nesta rodada | Desconhecida |
| PublicNode (RPC) | 3,4 | 21 | Não publica limite por cliente ([3], [4]) | Desconhecida |

### Redundância gratuita

| Opção | Limite gratuito | Serve para | Observação |
|---|---|---|---|
| Nós públicos da BNB Chain, já usados como reserva | 10 mil consultas em 5 minutos ([5]) | Saldos e leituras de contrato | **`eth_getLogs` é desativado neles** ([5]). Não substituem o PublicNode no histórico de transferências |
| dRPC | 50 milhões de unidades em 30 dias, 25 por segundo ([6]) | Saldos e leituras | Há relato de `eth_getLogs` limitado a 100 blocos na Ethereum ([4]). O agente pede 666 |
| Ankr | 200 milhões de créditos por mês, com chave ([4]) | Histórico de transferências | Relato de até 3.000 blocos na Ethereum ([4]). Exige cadastro do Kauan |
| Chainstack | 3 milhões de unidades por mês, com chave ([7]) | Saldos e leituras | Logs limitados a 100 blocos no plano gratuito ([8]) |

**Recomendação:**

1. Não acrescentar fonte agora. A nova tentativa trata a falha que foi medida, e ela não custou nenhuma compra.
2. Medir na 524 os erros por tipo. Se a recusa do `eth_getLogs` continuar, a Ankr gratuita é a primeira candidata, com teste na BNB Chain e autorização do Kauan.
3. Não aumentar o uso da GeckoTerminal. A documentação diz que o acesso sem chave não é indicado para consultas programadas e pede atribuição ([2]).

### Travamento da tela

**Causa raiz.** A exportação manual escrevia 49.700 linhas de observações e o resumo na thread da tela. O atraso de 5.365 ms coincide com ela.

**Um atraso da tela atrasa o motor?** Sim. Monitor, scanner, ordens e stops usam a mesma thread e esperam o mesmo tempo. Naquele momento não havia posição aberta. Com uma posição, o stop teria esperado cerca de 5 segundos.

**Correção.** A exportação trabalha com cópias, fora da tela. Com 50.400 observações, a tela ficou ocupada por 2 ms, e o resto levou cerca de 9 segundos em segundo plano. Atrasos de 1 segundo ou mais passam a ser gravados em `atrasos_tela.csv`, com a etapa em curso, memória, CPU, posições e ordens.

**Limite:** a causa do atraso de 1.976 ms na abertura do programa não foi investigada a fundo. Fora esses dois, o maior foi de 980 ms, com mediana de 209 ms.

## 6. As operações da 521

São três agora. A comparação completa está em [REVISAO-OPERACOES-521.md](REVISAO-OPERACOES-521.md).

- **GMC (ganho na 521):** vendeu o resto com uma cotação do scanner cerca de 30 segundos mais velha que a do monitor. A 524 recusa essa cotação e não faria a compra naquele momento.
- **量子狗 (perda na 521):** a compra foi em um momento de perda de força, só passou no perfil Agressivo e não tinha evidência social. O stop agiu na primeira cotação que o atingiu. A 524 não faria a compra naquele momento.
- **POPCZ (ganho na 521):** a 524 também compraria, cerca de 26 segundos depois, e também ganharia, 15% menos.
- **Custo da 524:** quando não dá para saber qual cotação é mais nova, o stop espera a próxima, em geral 13 segundos e até cerca de 30.

São três operações. Elas não mostram se a 524 rende mais ou menos.

## 7. Frente B

Os três estudos só observam e não mudam compras nem vendas. Cada um tem PR e relatório próprios. Os resultados abaixo foram informados por essas partes.

- **Custos (PR 16):** a conta dos custos e do resultado líquido está certa, sem cobrança dupla. O gás simulado é pessimista. Entradas de US$ 25 e US$ 50 passam do limite de exposição de US$ 15. Com duas operações, o tamanho ideal é inconclusivo.
- **Concorrentes (PR 17):** 358 nomes se repetem em 1.929 contratos. Ser o primeiro não protege: 62 de 74 primeiros conhecidos perderam mais de 90% da liquidez. A alta de 708% do 量子狗 como oportunidade executável é inconclusiva.
- **Rejeições (PR 18):** em 623 contratos, 464 rejeições foram corretas, 101 eram risco de segurança e nenhuma era uma oportunidade comprovadamente executável. O PR também corrige defeitos do Shadow que continuam no PR 15: contrato comprado que vira estudo de rejeição, lote sem resposta contado como par ausente e perdas quase totais fora das medianas.

**O que falta:** os PRs 16, 17 e 18 foram testados cada um sobre o PR 15, mas **nunca os três juntos**. O PR 16 já traz as correções de uma segunda revisão própria.

| PR | Commit, já com o código `df42f7b` | Windows |
|---|---|---|
| 16 | `fe73bae` | 296.588 verificações, nenhuma falha |
| 17 | `4cb9616` | 294.656 verificações, nenhuma falha |
| 18 | `e4d5bab` | 294.399 verificações, nenhuma falha |

Nos três, segundo as partes, as decisões do motor são idênticas às do PR 15.

## 8. Trocar a 521 pela 524 antes das 72 horas

**Recomendo antecipar**, depois da revisão e da autorização.

- A 521 tem defeitos comprovados que afetam o resultado: comprou três vezes com a mesma cotação da ordem e vendeu uma vez com cotação antiga. Continuar acumularia operações com regras que serão trocadas.
- A 524 usa outra coorte, V7.4. Os resultados da 521 não podem ser somados aos dela.
- As primeiras horas já deram o que era mais útil: causas de falha, uso das fontes e três casos reais para teste.

**O que se perde:** a prova de que a 521 aguenta 72 horas seguidas. Vazamentos lentos e falhas raras só aparecem em uso longo, e isso terá de ser provado na 524.

**Passos sugeridos:**

1. O ChatGPT revisa o PR 15 e o Kauan autoriza.
2. O Kauan exporta o diagnóstico final da 521 e guarda uma cópia da pasta de dados.
3. O Kauan fecha a 521, sincroniza a hora do Windows e só depois abre a versão nova.
4. Publicar o PR 15. A 521 fica registrada como **interrompida, não concluída**.
5. Começar as 72 horas completas na 524, sem publicar nada durante a contagem.

**Decisão sobre a Frente B:** se o ChatGPT aprovar os PRs 16, 17 e 18 na mesma rodada, vale juntá-los antes de publicar, com nova suíte completa. Publicá-los depois recomeçaria as 72 horas. Se a revisão demorar, a 524 não precisa esperar por eles.

## 9. Testes da segunda rodada

| Medida | Resultado |
|---|---|
| Suíte completa no Windows, commit `df42f7b` | 294.257 verificações, 97 grupos, nenhuma falha. [Ver a execução](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52113757043) |
| Suíte completa no Linux | 294.232 verificações, 97 grupos, nenhuma falha |
| Testes novos | 8 grupos: quarentena, estudos sociais, respostas das fontes, atraso da tela e quatro das operações |
| Decisões do motor, antes e depois das correções | 84.076 linhas idênticas |
| Teste longo, sequências 5 a 10 | 3.600 passos, 285 reinícios, 4.156 compras e 4.821 vendas, nenhuma falha. As sequências 1 a 4 tinham passado na rodada anterior, antes destas correções |
| Carteiras da 521 | Abrem, salvam e voltam para a 521 com os mesmos saldos, posições e históricos |
| Caso Ave | 45 verificações, nenhuma diferença |
| Desempenho com 1.000 tokens, Linux | Listas 43 ms, pintura 39 ms, avaliação 469 ms. A rodada anterior deu 37, 39 e 441 ms |

O teste longo compra em três carteiras e confere as nove a cada passo, com posições abertas, vendas parciais e falhas das fontes. Depois de cada reinício, o disco tem de ser igual à memória. A suíte também encerra o programa à força 30 vezes. Quarentena, fichas e diagnósticos têm testes próprios de reinício, e o laboratório é testado para não misturar sessões. O replay é conferido na abertura de carteiras da 521, em que o arquivo mantém todo o conteúdo anterior.

**Falha no caminho:** a primeira rodada no Windows, em `3ab1879`, não compilou. Um `using` novo deixava `Timer` ambíguo no arquivo único. Os testes locais compilavam os arquivos separados e não viram o problema. Agora também compilo o arquivo único antes de enviar.

A segunda rodada, em `98faac7`, teve uma falha entre 97 grupos: um teste novo dos estudos sociais pede 30 contratos em uma consulta, e o servidor simulado do Windows recusa endereços com um trecho acima de 260 caracteres. O defeito era do servidor de teste, não do programa, e nenhuma verificação foi retirada.

**Limite conhecido do PR 15:** na aba Estratégias do laboratório, operações sem cotação saem da amostra e aparecem só na contagem "Sem cotação". A aba pode tratar como completa uma amostra que não é. Afeta apenas a sugestão do laboratório, nunca o motor. A correção está no PR 16.

**O que ainda não foi provado:** fontes reais, J7 real, uso prolongado, a pasta real do Kauan e resultado financeiro. A ordem entre cotações de endereços diferentes continua sendo uma inferência, porque o DEX Screener não informa a hora do preço.

### Fontes

- [1]: [CoinPaprika, limites da API do DEX Screener](https://coinpaprika.com/education/dexscreener-api-rate-limits-explained/), conferidos por eles em 23/09/2026. A [referência oficial](https://docs.dexscreener.com/api/reference) não mostrou esse número na leitura que fiz
- [2]: [CoinGecko, API pública sem chave](https://docs.coingecko.com/docs/keyless-public-api)
- [3]: [OnFinality, limites do PublicNode](https://www.onfinality.io/en/rpc-assistant/publicnode-rate-limit)
- [4]: [Chainstack, comparação de RPC gratuitos](https://chainstack.com/learn/compare/free-ethereum-rpc/), testes feitos na Ethereum
- [5]: [BNB Chain, endpoints JSON-RPC](https://docs.bnbchain.org/bnb-smart-chain/developers/json_rpc/json-rpc-endpoint/)
- [6]: [dRPC, limites](https://drpc.org/docs/howitworks/ratelimiting)
- [7]: [Chainstack, RPC da BNB Chain](https://chainstack.com/learn/how-to/how-to-get-bnb-smart-chain-rpc-endpoint-for-rwa/)
- [8]: [Chainstack, limites do eth_getLogs](https://docs.chainstack.com/docs/understanding-eth-getlogs-limitations)

## 10. Primeira revisão, sobre os PRs 9 a 14

Texto da primeira rodada, no commit `5663414`, mantido como histórico. Onde ele difere das seções 1 a 9, valem as seções 1 a 9.

**Resultado:** os seis pontos e a dúvida da quarentena foram **confirmados**, reproduzidos e corrigidos, cada um com teste de regressão. Nenhum foi contestado. O portfólio e o cartão de PNL foram retestados e não tiveram defeito. As três builds passam juntas na suíte completa.

Nada foi publicado nem mesclado na `main`. A 521 e a validação de 72 horas não foram tocadas. O J7 real não foi conectado e o envio externo continua desativado. Stops, alvos e valores de entrada não mudaram.

### 10.1. O que está na integração

Branch `claude/integracao-522-524`, [PR 15](https://github.com/ozkauan/bnb-intelligence-agent/pull/15), em rascunho e marcado para não mesclar. Commit testado: `5663414`. O commit que traz este relatório muda só documentos.

| Build | PR | Commit | Windows |
|---|---|---|---|
| 522, cotações, quarentena, carteiras, viabilidade e fichas | [13](https://github.com/ozkauan/bnb-intelligence-agent/pull/13) | `2dfd13a`, mais `c39b022` só com testes | Passou |
| 523, J7 e narrativas | [10](https://github.com/ozkauan/bnb-intelligence-agent/pull/10) | `643f93d` | Passou |
| 524, portfólio | [9](https://github.com/ozkauan/bnb-intelligence-agent/pull/9) | `1da4c80` | Passou |
| 524, cartão de PNL | [11](https://github.com/ozkauan/bnb-intelligence-agent/pull/11) | `e0fa2f3` | Passou |
| 524, diagnósticos | [12](https://github.com/ozkauan/bnb-intelligence-agent/pull/12) | `c97c5b0` | Passou |
| 524, laboratório | [14](https://github.com/ozkauan/bnb-intelligence-agent/pull/14) | `7c37543` | Passou |

**Número final: 524**, em `release-version.txt` e no programa. A última publicada é a 521. A proposta é uma única publicação, sem lançar 522 e 523 separadamente. O motor é V7.4, porque as regras de compra da 522 mudaram em relação à V7.3 da 521.

O programa junto tem 1,19 MB. O limite do instalador é 2 MB.

### 10.2. Pontos da revisão

| Ponto | Veredito | Antes | Depois |
|---|---|---|---|
| 1. Acompanhamento com cotação recusada (522) | Confirmado | Na sequência A, B, A, a cotação antiga virava resultado do Shadow, dos retornos e das fichas. O par exato nem era conferido | A recusada é gravada com o motivo, e a mesma janela espera a próxima útil. Nada disso muda a carteira |
| 2. Coleta do scanner com preços descartados (522) | Confirmado | Qualquer resposta renovava a coleta, e a validação podia seguir sem cotação útil | Só conta cotação aceita e não congelada, com a hora original. Preço estável com atividade nova continua valendo |
| 3. Laboratório compra o que a 522 recusaria (524) | Confirmado | A mesma foto servia de fila e de confirmação | Espera outra leitura e expira em 45 s, como o motor e o replay |
| 4. Imposto desconhecido como zero (524) | Confirmado | Rejeitada sem imposto virava operação com lucro | "Sem dados", na compra e na venda. Zero verificado continua entrando |
| 5. Relatório anterior apagado (524) | Confirmado | Com o controle no nº 28 e o par nº 29 completo, o 29 era apagado | Um relatório completo nunca é substituído. Número, período e agenda são retomados do último da pasta |
| 6. Ausência de registro e ausência de narrativa (523 e 524) | Confirmado | Vínculo estável virava desconhecido depois de 61 min, e continuava "orgânico" por 59 min com a fonte desligada | A 523 grava a cobertura da fonte em `social_coverage.csv`, e a 524 só responde quando há cobertura |
| Quarentena com cópias | Confirmado como critério fraco | Três cópias da mesma resposta bastavam. Resposta vazia e queda de conexão não zeravam a contagem. A prova não envelhecia | Três observações diferentes em pelo menos 10 s, contagem reiniciada nas falhas e prova da BNB Chain com até 60 s. **Ainda tinha dois defeitos, corrigidos na seção 3** |

Os testes novos dos pontos 1, 2, 5, 6 e da quarentena foram executados no código antigo e falharam nele. Nos pontos 3 e 4, o defeito foi reproduzido no código antigo, como descrito no relatório da parte.

#### GoPlus e BNB Chain, opção A

O bloqueio continua, por decisão do Kauan. `divergencia_criador` registra as duas leituras, o endereço consultado, o bloco e as idades. Cada caso abre um estudo separado no Shadow. O laboratório e os diagnósticos não somam esses estudos às rejeições comuns. O monitor das posições abertas não depende dessa leitura. A GoPlus não informa a data do dado, então a idade registrada é a da consulta.

#### Defeitos encontrados além da revisão, já corrigidos

- **522:** o replay também tratava imposto ausente como zero.
- **523:** os estudos sociais de preço aceitavam cotação recusada, como no ponto 1.
- **523:** a queda da fonte era marcada na hora em que foi percebida, e não no último sinal de vida.
- **523:** uma linha de token perdida no disco não era gravada de novo.
- **524:** o laboratório comprava com leitura de mais de 12 s, aceitava a volta de uma leitura antiga e ignorava a suspeita em outro pool do mesmo token.

### 10.3. Resultado por cenário

Todos no commit `5663414`, build 524.

| Cenário | Resultado | Onde |
|---|---|---|
| GMC, fila e confirmação idênticas | Motor, replay e laboratório esperam. Sem mudança, a ordem expira | `524 lab revisao GMC` |
| GMC, mesmo preço e atividade nova | Os três compram | `524 lab revisao GMC` |
| GMC, compra histórica forçada | Reproduzida sem mudança | `524 lab revisao GMC` |
| GMC, foto do scanner repetida depois de cerca de 30 s | Recusada, e a posição continua aberta | `524 lab revisao GMC` |
| GMC, queda rápida verdadeira | Vende na hora | `524 lab revisao GMC` |
| GMC, linha do Shadow posterior à venda | Não preenche uma venda anterior | `524 lab revisao GMC` |
| Ave, sequência e custos da investigação | 45 verificações, nenhuma diferença. O stop continua legítimo | Teste avulso `InvestigacaoAve-522.cs` |
| Produtor real da 523 com leitor real da 524 | Acordo minuto a minuto em duas sessões, com queda, reinício, atraso e encerramento à força | `523+524` e `integracao cobertura social` |
| Compra, venda parcial e venda final | Histórico, caixa, portfólio, ficha e cartão mostram o mesmo resultado | `integracao mesmo resultado` |
| Cartão de PNL | PAPER MODE presente no arquivo salvo, valores ocultos não vazam e a carteira exibida é respeitada | `524 cartao arquivo final` |

Do caso GMC foram usados só os números públicos de mercado. Contrato e pool dos testes são fictícios.

### 10.4. Testes do conjunto

| Medida | Resultado |
|---|---|
| Suíte completa no Linux | 294.109 verificações, 89 grupos, nenhuma falha |
| Suíte completa no Windows | 294.133 verificações, 89 grupos, nenhuma falha. [Ver a execução](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52061909886) |
| Decisões do motor, 522 e conjunto | 84.076 linhas idênticas. 523 e 524 não mudam nenhuma compra |
| Decisões do motor, 521 e conjunto | 344 aprovações viram 339, e toda diferença é um bloqueio a mais |
| Teste longo | 30 encerramentos forçados e 2.400 passos aleatórios com 216 reinícios (4 das 10 sequências), sem perda. Interrompi as outras 6 por tempo |

#### Falhas que apareceram no caminho

A primeira rodada do conjunto no Windows teve três grupos com falha. Uma rodada no Linux com a máquina sobrecarregada teve mais um. As quatro causas estavam nos testes, e nenhuma verificação foi retirada:

- **`523 cobertura`:** o teste lia um registro que o programa ainda tinha aberto, o que o Windows não permite.
- **`523 cotacao recusada`:** duas respostas no mesmo passo do relógio do Windows, de cerca de 15 ms, não têm ordem provável. Reproduzido com 0 ms de intervalo. Com 1 ms a recusa funciona. Consultas reais ao mesmo endereço ficam segundos distantes.
- **`523 conexao simulada`:** o teste conferia a entrega antes de ela acontecer em outra thread.
- **F12 durante uma venda manual:** a venda podia terminar antes de o teste apertar F12. O teste agora segura a resposta até o F12. Sem a trava do F12, ele falha.

O limite de tempo da verificação no GitHub subiu, porque a suíte soma três builds. `publicar.yml` não foi alterado.

### 10.5. Desempenho, memória e recursos gráficos

Mesma máquina Linux, com 1.000 tokens:

| Medida | 521 | 522 | Conjunto |
|---|---|---|---|
| Atualizar listas | 34,1 ms | 34,0 ms | 36,8 ms |
| Pintar a tela | 35,9 ms | 37,0 ms | 38,8 ms |
| Ciclo de avaliação | 422 ms | 410 ms | 441 ms |
| Memória depois de 300 trocas de tela | +645 KB | +733 KB | +844 KB |

No Windows, um teste novo abre as 43 telas e o editor do cartão oito vezes. Depois da segunda volta, os objetos GDI ficaram em 174, os objetos USER em 683, e a memória cresceu 5 KB. A troca de tela mais lenta levou 59 ms.

Os servidores do GitHub variam bastante. O tempo de pintura com 1.000 tokens foi de 33 a 108 ms entre as rodadas, e o maior valor é da própria 521. Por isso a comparação de tempo usa a mesma máquina.

### 10.6. Carteiras e históricos

A 521 publicada gravou uma pasta completa com dados fictícios: nove carteiras, vendas parciais, posições abertas, observações, estudo do Shadow, replay e configurações. Depois:

1. O conjunto abriu, percorreu telas e salvou essa pasta.
2. Os 1.612 valores gravados pela 521 foram comparados. Só mudou o carimbo de revisão de cada carteira, que muda em todo salvamento.
3. O replay manteve todo o conteúdo anterior.
4. A 521 abriu de novo a pasta salva pelo conjunto e leu os mesmos saldos, posições, históricos e configurações.

Carteiras gravadas pelas builds 501, 506, 510 e 515 também abrem, na suíte normal. Os arquivos novos ficam separados dos antigos.

### 10.7. O que ainda não foi provado

- **Fontes reais.** DEX Screener, GoPlus, Honeypot.is e RPC foram simulados.
- **J7 real.** Só há um servidor simulado, baseado na documentação pública. O primeiro acesso autorizado pode mostrar diferenças de formato.
- **Computador do Kauan e uso prolongado.** As 72 horas da versão nova só podem começar depois da publicação.
- **Pasta real do Kauan.** A compatibilidade foi testada com dados fictícios. Vale guardar uma cópia da pasta de dados antes de atualizar.
- **Ordem das cotações.** O DEX Screener não informa a hora do preço. Se endereços diferentes trazem respostas distintas e nada indica a ordem, vale a consulta mais recente depois de 15 segundos.
- **Uma falha antiga sem causa provada.** O grupo `impostos` falhou uma vez durante o trabalho na 522 e não se repetiu. O teste agora mostra o estado da fonte se voltar a acontecer.
- **Resultado financeiro.** Nenhum teste mostra que as estratégias dão lucro.

### 10.8. Antes de publicar

1. Terminar as 72 horas da 521 e guardar o diagnóstico completo.
2. Receber a segunda revisão do ChatGPT.
3. Ter a autorização do Kauan.

A publicação recomeça a validação de 72 horas, agora na 524. O roteiro mais simples é publicar só a integração. Os PRs separados ficam para leitura.

### 10.9. Detalhes por parte

- [522](REVISAO-522.md), seção 13
- [523](REVISAO-523.md), seção 8
- 524: [portfólio](REVISAO-524-PORTFOLIO.md), [cartão](REVISAO-524-CARTAO.md), [diagnósticos](REVISAO-524-DIAGNOSTICOS.md) e [laboratório](REVISAO-524-LABORATORIO.md)
- Testes do conjunto: `tests/Integracao.cs` e `tests/Integracao523524.cs`

## 11. Terceira rodada: relógio, exportação e terceira operação

Responde à auditoria consolidada de 27/12/2026. Código em `a4c3482`.

### 11.1. Respostas

| Pergunta | Resposta |
|---|---|
| Existe defeito que impeça publicar a 524? | Existiam dois, **corrigidos** neste PR: a dependência do relógio do computador e o ZIP com dois instantes. Não conheço outro |
| A atualização preserva carteiras e históricos? | **Sim, em teste com dados fictícios** gravados pela própria 521, inclusive voltando para ela. A pasta real não foi testada |
| A terceira operação revelou regressão? | **Não.** A 524 compra, mantém estratégia e perfil, e sai pelas mesmas regras |
| Há justificativa técnica para continuar a 521? | Só a prova de estabilidade em uso longo, que a 524 terá de dar de qualquer forma |
| É recomendável começar as 72 horas completas na 524? | **Sim**, depois da revisão do ChatGPT, da autorização do Kauan e de acertar a hora do Windows |

### 11.2. Relógio do computador: confirmado

| Item | Resposta |
|---|---|
| Evidência | Pools vistos pelo programa antes de terem nascido, com diferença de até 3 minutos, e só 36 candles aceitos onde deveriam ser 39. A Frente B chegou ao mesmo valor pelos blocos da BNB Chain |
| Causa raiz | O programa comparava horas vindas da rede com a hora local, sem conferir se ela estava certa |
| Impacto na 521 e na 524 | A prova de que um pool esvaziou era sempre recusada. Uma perda total não seria confirmada e uma posição em quarentena não sairia dela. Os 3 candles mais novos eram descartados, e estrutura e razão de volume chegavam atrasadas |
| Correção | A hora vem do cabeçalho `Date` das respostas normais, sem consulta extra. Precisa de dois servidores de acordo. Diferença até 5 segundos ou desconhecida não muda nada. O painel avisa a partir de 30 segundos, e `relogio.csv` registra |
| O que não muda | Horas criadas no próprio computador continuam comparadas entre si. Nenhum limite de tempo foi alterado |
| Teste | `524 relogio do computador`: 190 segundos de atraso, adiantamento, servidor errado, servidores que discordam, cópia de cache, prova do pool e candles |
| Limite | A correção muda os indicadores de entrada em relação ao que a 521 viu. O efeito nas três operações é inconclusivo, porque os candles não ficam no diagnóstico |

### 11.3. Exportação

| Hipótese | Veredito | Causa e correção |
|---|---|---|
| O novo atraso de 6,4 segundos na tela é a exportação | **Confirmado** | Coincide com a exportação anterior, feita na thread da tela da 521. Não havia posição aberta. A 524 já resolve |
| O ZIP em segundo plano mistura instantes | **Confirmado, só na 524** | As carteiras eram copiadas no início, e operações, fichas e estabilidade eram escritas cerca de 9 segundos depois. Uma venda no meio daria totais diferentes. Agora tudo que muda com uma ordem é copiado em uma única volta da tela, e os registros são cortados nesse ponto |
| O monitor para durante a exportação | **Refutado na 524** | O teste compra e vende enquanto o ZIP é escrito |

**Teste:** `524 exportacao durante operacoes` faz seis exportações, começando sem posição, com posição inteira e com metade dela. Durante cada uma acontecem compra, venda parcial, venda final e gravação da carteira. Resumo, operações, custos e eventos das posições batem com o instante escrito no pacote. Sem a correção, o teste falha.

### 11.4. RPC −32602

São 26 recusas agora, contra 22. As quatro novas são do mesmo tipo, `eth_getLogs` logo depois da leitura do bloco atual, e **ficam cobertas** pela nova tentativa da 524. A causa continua muito provável, e não provada, porque a 521 não gravou a mensagem do nó.

**Correção do que eu disse antes:** a frase "nenhuma compra foi perdida" era forte demais. Uma das recusas novas aconteceu no POPCZ quando o setup já estava válido, com pontuação igual ao mínimo. Ela pode ter atrasado o início da observação. A leitura seguinte já ficava abaixo do mínimo, então uma compra ali é improvável, mas o registro não permite afirmar.

### 11.5. Conexões por servidor: confirmado

Apontado pela Frente E. O Windows abre só duas conexões por servidor, e consultas lentas dos estudos podiam segurar a cotação de uma posição aberta. O limite passou para 8. O número de consultas não muda. **Teste:** `524 consultas simultaneas`. No Linux, com três consultas lentas de 1,5 segundo abertas, a cotação esperava 1.288 ms e agora leva 2 ms.

### 11.6. Testes desta rodada

| Medida | Resultado |
|---|---|
| Suíte completa no Linux | 294.325 verificações, 102 grupos, em duas partes, nenhuma falha |
| Suíte completa no Windows, commit `a4c3482` | 294.350 verificações, 102 grupos, nenhuma falha. [Ver a execução](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52147065465) |
| Decisões do motor, antes e depois | 84.076 linhas idênticas |
| Carteiras da 521 | Mesmos saldos, posições e históricos na 524, e de volta na 521 |
| Correções desligadas de propósito | Os testes do relógio e da exportação falham |

**Falha no caminho:** em `7452ec4`, o Windows passou em 101 dos 102 grupos. O teste do relógio simulava a hora pelo cabeçalho `Date`, que o Windows escreve sozinho em um servidor local. O defeito era do servidor de teste. A hora agora é trocada na chegada, e nenhuma verificação foi retirada.

**O que falta provar:** fontes reais, uso prolongado, a pasta real do Kauan e o comportamento quando a hora do Windows é acertada com o programa aberto. Por isso o acerto deve ser feito com o programa fechado.
