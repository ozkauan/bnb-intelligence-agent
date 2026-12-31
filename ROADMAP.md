# Roadmap

Objetivo: descobrir, só com paper trading, se o agente tem vantagem estatística duradoura depois dos custos. Nenhuma etapa inclui carteira real, chave privada ou assinatura de transação.

Atualizado em 31/12/2026. Este documento diz o que vem depois. O que está publicado, em revisão ou em andamento fica no [estado atual](docs/memoria/PROJECT_STATE.md), e as hipóteses em teste, nos [experimentos](docs/memoria/EXPERIMENTS.md).

## Numeração

**O número da build só é dado na publicação.** Etapas futuras têm nome, não número. Antes, on-chain, validação quantitativa e validação operacional estavam reservadas como 525, 526 e 527. A 525 saiu com o Portfólio, a 526 com a rodada estrutural e a 527 com a rodada P0. Nenhuma das três etapas foi cancelada. O que já saiu está no [histórico de builds](docs/memoria/BUILDS.md).

## Etapas

| Ordem | Etapa | Antes chamada de | Depende de | Custo | Situação |
|---|---|---|---|---|---|
| 1 | **Rodada estrutural:** diagnóstico contínuo, proteção das saídas, inteligência analítica e memória | | 525 | Nenhum | Publicada na 526. Ver [estado atual](docs/memoria/PROJECT_STATE.md#rodada-estrutural) |
| 1b | **Rodada P0:** [prevenção de rug pulls](#prevenção-de-rug-pulls), [inteligência on-chain](#inteligência-on-chain), RPC e dados para aprendizado | | 526 | Nenhum | Publicada na 527, só medição e com as consultas desligadas. Ver [estado atual](docs/memoria/PROJECT_STATE.md#rodada-p0) |
| 1c | **Rodada P1:** confiabilidade, observação de três redes, execução realista, investigação de operações, sinais forenses e modelos em Shadow | | Transição do atualizador publicada | Nenhum | Implementada, em revisão. Ver [estado atual](docs/memoria/PROJECT_STATE.md#rodada-p1) |
| 1d | **Rodada P1.1:** integridade financeira, saídas isoladas do 429, scanner corrigido, conferência dos custos e central de prontidão | | Rodada P1 aceita | Nenhum | Implementada, em revisão. Ver [estado atual](docs/memoria/PROJECT_STATE.md#rodada-p11) |
| 2 | Medir os sinais da P0 e da P1 com dados reais e decidir quais merecem virar regra | 525 | P0 revisada e semanas de coleta | Grátis. Parte pode exigir chave | Planejada |
| 3 | [Validação quantitativa](#validação-quantitativa) | 526 | Dados reais acumulados | Nenhum | Parte adiantada na 516, no laboratório da 524 e na rodada estrutural |
| 4 | [Validação operacional](#validação-operacional) | 527 | Todas | Nenhum | Registro de 72 horas pronto na 521 |
| 5 | [Smart money](#sem-número-smart-money) | Sem número | On-chain | Pode exigir serviço pago | Planejada |
| 6 | [Pontuação integrada e interface](#pontuação-integrada-e-interface) | Depois da 527 | Validação quantitativa | | Planejada |
| Em paralelo | [Nuvem, motor separado e outras redes](#nuvem-motor-separado-e-outras-redes) | | Autorização por etapa | Zero até o servidor. Depois, a escolher | **Só plano** |

A ordem de 2 a 6 é proposta e depende do Kauan. Seguem fora, por decisão dele: smart money, otimização automática de estratégias, treino de modelos e negociação real.

**Por que on-chain vem antes da validação quantitativa:** um sinal só pode ser medido a partir do dia em que começa a ser gravado. Os sinais novos entram **só como registro**, e nenhum vira filtro ou pontuação antes de ser medido.

**Publicação:** nada sai sem autorização explícita do Kauan. Na regra publicada, build nova recomeça as 72 horas. Ver [validação e compatibilidade](docs/memoria/VALIDATION.md).

## Regras para toda versão

- Somente paper trading. Histórico, carteiras, configurações e funções existentes são preservados.
- Nenhum dado fictício em produção. Dado ausente nunca conta como sinal de segurança.
- Cada indicador é identificado como **comprovado** (lido na blockchain) ou **estimado** (heurística).
- APIs gratuitas quando viáveis. O que depender de serviço pago é avisado antes de começar.
- Cache, controle de requisições e recuperação de falhas em toda fonte nova.
- Replay e agente ao vivo usam a mesma lógica de decisão.
- Mudou regra de negociação, muda a coorte.
- Parâmetros não são ajustados com os dados reservados para validação.
- `Agent.cs` é dividido aos poucos em módulos testáveis (PR 5). O atualizador instalado aceita um só arquivo, então os módulos são reunidos antes de publicar.
- Uma branch e um PR por versão, com testes passando, documentação de limites e revisão. Nada vai direto para a `main`: o merge publica para os usuários.

## Build 518: estabilidade

Concluída quando:

- [x] Os nove defeitos do plano corrigidos e cobertos por teste
- [x] Os onze cenários de falha do plano cobertos por teste
- [x] Testes passando no Windows pelo GitHub Actions
- [x] PR revisado e mesclado
- [ ] 72h seguidas no Windows com APIs reais, sem falha crítica nem carteira inconsistente

## Build 519: divisão do código

Concluída quando:

- [x] `Agent.cs` dividido em módulos, reunidos em um só arquivo antes de publicar
- [x] Programa gerado igual ao da 518 (só o número da build muda), sem mudança de comportamento nem de coorte
- [x] Todos os testes da 518 passando sobre o código reunido

## Build 521: auditoria e correção estrutural

Concluída quando:

- [x] Cada ponto da auditoria conferido nos registros originais
- [x] Origem, qualidade e contradição de cada dado crítico na tela
- [x] Funil em que a soma das classes é igual ao total avaliado
- [x] Custos detalhados iguais às contas do motor
- [x] Diagnóstico completo, conferido antes da exportação
- [x] Decisões idênticas às da 520 com as mesmas entradas
- [x] Pontos das duas revisões do PR 8 corrigidos e cobertos por teste
- [x] PR revisado e mesclado
- [ ] 72h seguidas no Windows com APIs reais, comprovadas pelo relatório de estabilidade

## Build 522: integridade das cotações e qualidade das decisões

Detalhes, evidências e limites em [REVISAO-522.md](REVISAO-522.md). Coorte nova: **V7.4**.

Todos os itens marcados foram testados **só com dados fictícios** e servidor simulado:

- [x] Uma cotação antiga não substitui uma mais nova, em nenhum fluxo
- [x] Origem, recebimento e processamento separados; repetição e cotação congelada identificadas
- [x] Observação e compra exigem uma cotação que não existia na decisão anterior, também no replay
- [x] Carteira exibida acompanha a do agente, e trocar só a exibição não muda quem compra
- [x] Viabilidade econômica na tela e no diagnóstico, com critérios em Shadow
- [x] Ficha de cada operação encerrada, com fatos, hipóteses e dados indisponíveis separados
- [x] Verificação automática no Windows
- [x] PR revisado e mesclado, dentro da 524
- [ ] Comportamento conferido com as fontes reais, depois da publicação
- [ ] Critérios em teste com 30 operações reais em cada grupo, antes de propor qualquer filtro

### Quarentena de liquidez

Até a 521, uma posição com liquidez suspeita e sem confirmação bloqueava novas compras na mesma carteira por tempo indeterminado. Era seguro, mas uma posição de US$ 5 podia parar a coleta de resultados por dias.

| Tempo sem confirmação | Comportamento |
|---|---|
| Até 5 min | Bloqueia novas compras e investiga |
| 5 a 30 min | Continua bloqueado e consulta também fontes alternativas |
| Após 30 min | Quarentena: outras compras voltam se todos os limites de risco passarem no pior cenário |
| Após 24h | Pendência prolongada, sinalizada na tela |
| Quando houver confirmação | Registra o resultado definitivo, ou volta ao normal se a liquidez voltar |

Os prazos são iniciais e experimentais.

- **Dinheiro:** o valor investido continua indisponível. Exposição, drawdown e perda diária contam a posição como perda integral.
- **Contrato:** continua monitorado e bloqueado para novas compras em todas as carteiras.
- **Estatísticas:** não conta como venda, vitória nem derrota até a confirmação. Aparece em separado, para que as pendências não melhorem os resultados.
- **Persistência:** início da suspeita, última leitura e motivo ficam salvos na carteira e sobrevivem ao reinício.
- **Tela:** patrimônio confirmado, patrimônio conservador, capital em quarentena, posições pendentes e tempo de investigação.
- **Leitura atual:** a quarentena só libera outras compras enquanto a fonte respondeu há menos de 5 min. Sem isso, a carteira volta a bloquear.
- **Volta ao normal:** exige três observações diferentes em pelo menos 10 s e saldo no pool confirmado na blockchain há menos de 60 s. Cópias não contam e conteúdo congelado não prova nada. Em pool sem negociações, a mesma resposta só conta com outra prova da blockchain.
- **Mesma regra** nas carteiras automáticas, na manual e no replay.
- **Coorte nova**, porque muda quando o agente pode comprar.

Concluída quando estes testes passarem:

- [x] Reinício durante a investigação e durante a quarentena preserva estado e tempo
- [x] Liquidez que volta depois da quarentena libera a posição sem registrar perda
- [x] Quarentena que ultrapassa o limite diário no pior cenário mantém as compras bloqueadas
- [x] Outras compras voltam após 30 min só dentro de todos os limites
- [x] Compra manual e automática seguem a mesma regra
- [x] Replay e agente chegam às mesmas decisões com a mesma sequência
- [x] Carteiras da 518 abrem sem perda de dados
- [x] Pendência de 24h é sinalizada, e nada é contado como resultado sem confirmação
- [x] Percentual do criador fora de 0 a 100 é tratado como desconhecido pelo motor
- [x] Definido pelo Kauan: uma leitura do RPC não desfaz a contradição da GoPlus. O bloqueio continua, e os casos são medidos no Shadow

## Build 523: narrativas e inteligência social

**Situação:** publicada dentro da 524, com o relatório [REVISAO-523.md](REVISAO-523.md). Nenhum serviço contratado, e a documentação do J7 não informa o preço do feed.

- **Feito, em observação:** agrupamento por assunto, cinco estágios (versão S1), sinais de spam, possíveis originais e cópias, registro da hora de recebimento, estudos de preço com controle e conexão com o J7 desligada por padrão.
- **Pendente:** teste com o J7 real, que depende de uma conta do Kauan; renovação automática do acesso de 12 horas; ajuste dos limites só com dados reais e versão nova. X e Telegram diretos não estão incluídos.

O planejamento original da etapa continua abaixo como referência.

- **Fontes possíveis:** X, comunidades públicas do Telegram, Reddit, notícias, Four.meme, tendências do DEX Screener e contas públicas do ecossistema BNB, sempre com acesso autorizado.
- **Narrativas:** crescimento de menções em 5, 15 e 60 minutos, autores únicos, velocidade, mensagens repetidas, token original e cópias, e relação entre menções e volume.
- **Estágio:** Emergente, Acelerando, Consolidada, Saturada ou Decadente.

- **Influenciadores:** quem mencionou primeiro, alcance e histórico dos tokens que mencionou antes.
- **Engajamento artificial:** contas novas, textos repetidos e crescimento sem autores diferentes. Também é heurística.
- **Eventos:** relação entre notícias e tokens do mesmo tema, com a hora de cada um.

**Viabilidade:** parcial sem gastar. Tendências do DEX Screener, Four.meme e notícias são gratuitas. No X, a contagem de menções recentes custa US$ 0,005 por consulta e cada post lido custa US$ 0,005. Contar as menções de 50 tokens por dia, quatro vezes cada, dá cerca de US$ 30 por mês; ler os posts custa bem mais. **Ordem sugerida:** começar pelas fontes gratuitas e só propor o X se elas mostrarem sinal na validação quantitativa.

Concluída quando:

- [ ] Custo mensal estimado e aprovado antes de usar qualquer fonte paga
- [x] Cada sinal é gravado com hora e versão, para a validação quantitativa compará-lo com operações sem o sinal (PR 10, só com teste simulado)
- [x] O agente funciona normalmente sem nenhuma fonte social (PR 10, só com teste simulado)

## Build 524: portfólio, inteligência analítica e automação

Depende das correções da 522, porque portfólio, fichas e comparações usam as mesmas cotações e carteiras. É dividida em PRs menores: portfólio avançado, compartilhamento de PNL em PNG e MP4, diagnósticos automáticos e laboratório de estratégias alternativas. A situação de cada parte está no respectivo PR.

- O laboratório só compara. Ele pode sugerir, mas **nunca altera a estratégia operacional sozinho**.
- O envio de dados a serviços externos nasce desligado.
- Todo resultado compartilhado leva a identificação PAPER MODE.

## Prevenção de rug pulls

Escolhida pelo Kauan em 28/12/2026, por causa de um caso observado, e iniciada no mesmo dia dentro da rodada P0: auditoria da liquidez, vendas de fato realizadas, acompanhamento de emergência e classes de risco explicadas. O que ficou pronto está no [estado atual](docs/memoria/PROJECT_STATE.md#rodada-p0).

- Começa por entender o caso: o que era visível antes da queda e o que só apareceu depois.
- Sinal novo entra primeiro só como registro. Virar filtro ou saída muda decisões e exige medição, autorização e coorte nova.
- Aproveita a quarentena de liquidez, a auditoria de contratos, o estudo das saídas e parte da [inteligência on-chain](#inteligência-on-chain).

## Inteligência on-chain

- **Reservas do pool lidas na blockchain.** A 518 usa essa leitura, em dois nós, para confirmar pool vazio. Falta usá-la quando o par some da API e em pools sem contrato próprio.
- **Bundles:** compradores nos primeiros blocos, compras no mesmo bloco, mesma origem de recursos, valores repetidos, distribuição e vendas coordenadas, percentual da oferta com grupos possivelmente relacionados.
- **Insiders:** carteiras ligadas ao criador antes do lançamento, transferências indiretas, participação conjunta na oferta e movimentações durante a posição.
- **Snipers:** compradores dos primeiros segundos, percentual comprado, percentual que ainda seguram, pressão potencial de venda e comportamento automatizado recorrente.
- **Holders avançados:** concentração real, separando pool, queima, contratos e carteiras possivelmente ligadas.
- **Clusters:** grupos por origem de recursos, transferências entre si e compras no mesmo bloco. É heurística e nunca vira prova.
- **Desenvolvedor:** transferências, lançamentos anteriores e destino de cada um.
- **Liquidez:** LP bloqueada, queimada ou disponível, prazo de desbloqueio, controle pelo desenvolvedor, remoções repentinas, alterações no contrato e diferença entre pool tradicional e liquidez concentrada.

**Viabilidade:** boa com serviço gratuito. O plano gratuito do MegaNode tem 10 milhões de unidades por mês. A 300 unidades por consulta de holders e 250 por consulta de transferências, dá cerca de 33 mil consultas de holders ou 40 mil de transferências por mês. Exige uma chave gratuita criada pelo Kauan, guardada só no computador. Bastam para os tokens que passam no mercado e no contrato, não para todos.

**Ordem sugerida:** holders e concentração real, depois criador, snipers e bundles, e por fim clusters e insiders, que gastam mais consultas e erram mais.

Concluída quando:

- [ ] Cada indicador mostra fonte, bloco, hora e se é comprovado ou estimado
- [ ] Sem dado suficiente, mostra "desconhecido" e nunca reduz o risco
- [ ] Resultado conferido à mão contra um explorador em pelo menos 30 tokens, com acertos e erros documentados
- [ ] Reinício não repete consultas já feitas, e o limite do RPC não atrasa a gestão de posições
- [ ] Os indicadores são só registrados no início. Virar filtro exige evidência da validação quantitativa e coorte nova

## Validação quantitativa

O PR 4 já trouxe para o replay observação, fila, saídas dinâmicas, limites de risco, dia local e último imposto conhecido. Falta:

- **Execução:** latência, falha de transação, gas variável, ordem parcial quando o modelo permitir, impacto na liquidez e períodos sem dados, com cenários de custo maior.
- **Histórico:** guardar e ler mais do que as capturas que cabem na memória.
- **Estatísticas:** taxa de acerto, profit factor, expectativa, retorno mediano, payoff, drawdown máximo, MAE, MFE, Sharpe, Sortino e intervalo de confiança.
- **Monte Carlo:** faixa provável de resultado e drawdown em outras sequências das operações.
- **Dependência:** resultado sem a melhor operação e sem as cinco melhores.
- **Aprendizado:** desempenho por market cap, idade, horário, concentração de holders, narrativa e estratégia, e quais filtros eliminam oportunidades boas ou deixam passar ruins. O agente só sugere alterações, testadas separadamente, com a estratégia original preservada para comparação.

- **Walk-forward:** ajustar em um período e medir no seguinte, repetindo ao longo do tempo.
- **Regime de mercado:** resultado separado por períodos de alta, queda e baixa atividade da BNB Chain.
- **Falsos positivos e negativos:** aprovados que perderam e rejeitados que teriam saída possível com lucro depois dos custos, usando o Shadow.

**Viabilidade:** o código pode ser feito já, sem custo. O resultado não: a amostra atual tem poucas operações encerradas, e nenhuma estatística séria sai dela. O limite do Shadow também deixa rejeições de fora, e isso precisa ser corrigido antes de medir falsos negativos.

### Dados reservados para validação

1. O histórico é dividido por data, nunca por sorteio: o mais antigo para desenvolver, o mais recente para validar.
2. A data de corte e a regra testada são escritas no repositório antes de olhar o resultado.
3. Depois de usado para decidir, um período de validação passa a ser de desenvolvimento. A próxima validação exige dados novos.
4. O número de variações testadas é publicado junto com o resultado, porque testar muitas aumenta a chance de uma parecer boa por sorte.

Concluída quando:

- [ ] A mesma sequência de capturas gera as mesmas decisões no replay e no agente, verificado por teste
- [ ] Cada estatística é conferida contra um cálculo independente
- [ ] Amostra pequena aparece como "insuficiente", não como resultado
- [ ] Relatório de validação feito com dados reais e as quatro regras acima

## Validação operacional

- **Testes longos:** 72h seguidas e depois 7 dias, com o relatório de estabilidade da 521 como prova.
- **Integridade:** conferência diária das carteiras, configurações e registros.
- **Desempenho:** medição no computador do Kauan, com CPU, memória e tempo de ciclo ao longo dos dias.
- **Recuperação:** queda de internet, disco cheio, suspensão do Windows e encerramento forçado durante uma posição.
- **Fontes ao vivo:** amostra diária conferida contra um explorador, com a taxa de erro de cada fonte.
- **Relatório de confiabilidade** com tudo isso em um só documento.

**Dependências e limites:** precisa do computador ligado e de APIs reais, então não pode ser concluída só com testes automáticos. Sem custo. Parte pode começar agora, em paralelo.

Concluída quando:

- [ ] 72h e 7 dias seguidos comprovados pelo relatório, sem falha crítica nem carteira inconsistente
- [ ] Cada falha provocada foi recuperada sem perda de dados
- [ ] Taxa de erro de cada fonte publicada, com o tamanho da amostra

## Sem número: smart money

Continua planejado, depois da inteligência on-chain, porque usa as mesmas consultas de carteiras.

- **Smart money:** base local de carteiras públicas com lucro realizado em 7, 30 e 90 dias, taxa de acerto, profit factor, retorno mediano, drawdown, número de operações, tempo de permanência, entradas antecipadas, tokens problemáticos e dependência de um único acerto. Corretoras, contratos, roteadores e carteiras com pouco histórico ficam de fora ou separados.
- **Convergência:** registrar quando várias carteiras consistentes entram no mesmo token.

Concluída quando:

- [ ] Custo mensal estimado e aprovado antes de usar qualquer fonte paga
- [ ] Cada sinal é gravado com hora e versão, para a validação quantitativa compará-lo com operações sem o sinal
- [ ] Carteiras são escolhidas só com dados anteriores à operação avaliada

## Pontuação integrada e interface

Pesos iniciais, experimentais:

| Segurança do contrato | Bundles e insiders | Narrativa | Smart money | Volume e fluxo comprador | Liquidez | Estrutura gráfica |
|---|---|---|---|---|---|---|
| 20% | 20% | 15% | 15% | 10% | 10% | 10% |

Alertas críticos continuam bloqueando, seja qual for a nota.

- **Interface:** painel de decisão, histórico detalhado de cada decisão, gráfico com entrada e saída, comparação de estratégias e exportação completa.
- **Monitoramento:** saúde, consumo e limites das APIs, relatório diário, alertas de mudança suspeita durante posições, avisos pelo Telegram e registro de travamentos.

Concluída quando:

- [ ] Cada nota mostra os componentes, a origem e o que estava faltando
- [ ] Nenhuma nota alta libera um token com alerta crítico, verificado por teste
- [ ] A pontuação supera a regra atual nos dados de validação. Caso contrário, fica só informativa
- [ ] O token do Telegram fica protegido no computador e fora de registros e exportações

## Nuvem, motor separado e outras redes

Pedido pelo Kauan em 28/12/2026, **só como plano**. Nada foi implementado nem contratado. O desenho, os riscos e os custos estão no [plano da nuvem](docs/memoria/CLOUD.md).

| Etapa | Conteúdo | Depende de |
|---|---|---|
| N1 e N2 | Tirar os parâmetros e o ciclo do motor de dentro da janela, sem mudar nenhuma decisão | Autorização. Entram sozinhas em uma versão |
| N3 e N4 | Motor sem janela no próprio computador e depois no Linux, com as mesmas decisões | N2 |
| N5 | Banco central e trava contra dois motores, no computador e no servidor | N3 |
| N6 | Servidor só em observação, por 7 dias | N5, conta e custo aprovados |
| N7 | Servidor como motor principal e Windows como interface | N6, coorte própria |
| Aprendizado de máquina | Treino fora do motor, com modelos primeiro em Shadow | Relatório de prontidão dos dados e decisão do Kauan |
| Base, Ethereum e Solana | Uma rede por vez, com custos, estratégias e calibração próprios. A P1 já observa Solana e Ethereum, desligada e sem compra | Resposta sobre vantagem na BNB Chain |

**Recomendação:** começar por N1 e N2. Custam zero, servem mesmo sem servidor e são o que mais reduz o risco das seguintes.

## Depois da 527

Registrado a pedido do Kauan em 29/12/2026, na autorização da 527. D1, D2 e D3 foram autorizados e implementados na [rodada de infraestrutura](docs/memoria/PROJECT_STATE.md#rodada-de-infraestrutura), sem publicação. **D4 a D6 não foram iniciados.** Cada um precisa de autorização própria.

| # | Item | O que se sabe | Cuidado |
|---|---|---|---|
| D1 | Correção dos cortes temporais coincidentes na primeira exportação congelada | **Implementado**, aguardando revisão: [PR 36](https://github.com/ozkauan/bnb-intelligence-agent/pull/36) | Quem usa a 527 não deve congelar com poucas amostras |
| D2 | Verificação estruturada do manifesto quando `cortes.json` estiver ausente | **Implementado**, aguardando revisão: PR 36 | Na dúvida, a exportação recusa e não altera a pasta |
| D3 | Ampliação segura da capacidade do atualizador | **Implementado**, aguardando revisão: [PR 35](https://github.com/ozkauan/bnb-intelligence-agent/pull/35). De 2 MiB para 16 MiB. Ver [REVISAO-INFRAESTRUTURA](REVISAO-INFRAESTRUTURA.md) | A primeira versão publicada com ele **precisa ter até 2 MiB**. Só depois dela o código pode crescer |
| D4 | Separação do motor da interface, para execução futura em servidor 24 horas | Desenho em [nuvem](#nuvem-motor-separado-e-outras-redes), etapas N1 a N7 | Mesmas decisões antes e depois. Servidor e custo têm autorização à parte |
| D5 | Diagnósticos automáticos e notificações móveis | Os relatórios automáticos locais existem desde a 524. Avisos fora do computador são a P13. Há um protótipo offline do Claude Duet (laboratório 47): observador em outra máquina, que avisa depois de 150 s de silêncio, e resumo com lista fechada de campos. Nunca foi aberto em um celular | Nada sai do computador sem opção ligada pelo Kauan. Credencial protegida e fora dos registros |
| D6 | Dimensionamento inteligente, entradas progressivas, Multi-Wallet e análise da capacidade de saída | O tamanho da entrada foi estudado nos PRs 16 e 19, experimentais. A P0 já estima a saída para a posição | Muda decisões. Exige medição, autorização e coorte nova. A entrada segue em US$ 5 |

## Depois da P1

E1 e E2 ficaram prontos na rodada P1.1, desligados. O resto não foi iniciado. Os quatro primeiros mudam decisões e pedem autorização e coorte nova.

| # | Item | Depende de |
|---|---|---|
| E1 | Filas separadas para o monitor de saídas, para que uma recusa ao scanner não o cale | **Pronto**, opção `filas_saida`. Autorização para ligar |
| E2 | Renovação da página de pools novos a cada 120 s, sem mais consultas à GeckoTerminal | **Pronto**, opção `scanner_corrigido`. Autorização para ligar |
| E3 | Descartar candle com unidade errada | Medição com o estudo ligado |
| E4 | BNB Chain como segunda origem para as saídas | Dados reais do estudo da frente A |
| E5 | Custo do Paper Mode por rede e por pool | Transações reais de terceiros para conferir as premissas |
| E6 | Primeiro modelo candidato | 14 dias de coleta, parentesco conhecido em metade das amostras e teste aberto uma só vez |

## Propostas futuras

Registradas a pedido do Kauan em 27/12/2026. **São propostas: nada foi contratado, conectado ou iniciado.** Cada uma precisa de autorização própria antes de começar.

**Limite para todas:** nenhum modelo de IA altera regras de risco, muda parâmetros ou autoriza operações, nem as simuladas. O motor nunca lê uma resposta de IA. Uma sugestão só vira mudança pelo caminho normal: hipótese, teste, revisão e autorização.

| # | Proposta | O que já existe | O que falta | Custo e dependência |
|---|---|---|---|---|
| P1 | Separar narrativa **inferida pelo mercado** de narrativa **confirmada por evidência social** | O setup Narrativa usa só nome, volume e atividade. A 523 observa publicações, sem influenciar o motor | Dois campos com nomes diferentes nas telas, fichas e registros. A confirmada mostra autor, hora e contrato citado. Sem fonte ligada, aparece "sem cobertura" | Grátis para separar. A evidência depende de P8 ou do X |
| P2 | Inteligência on-chain aprofundada | Holders, transferências recentes, permissões e reserva do pool | Escopo na [inteligência on-chain](#inteligência-on-chain) | Grátis, com chave do MegaNode |
| P3 | Detecção de bundles | Indício simples de muitos destinatários no mesmo bloco | Compradores dos primeiros blocos e origem dos recursos. Etapa on-chain | Igual a P2 |
| P4 | Identificação de insiders | Sobreposição entre criador e destinatários | Carteiras ligadas ao criador antes do lançamento. Etapa on-chain | Igual a P2, com mais consultas |
| P5 | Carteiras relacionadas | Nada | Grupos por origem, transferências e bloco. É heurística, nunca prova. Etapa on-chain | Igual a P2, com mais consultas |
| P6 | Histórico do desenvolvedor | Endereço do criador, quando a fonte informa | Lançamentos anteriores e o destino de cada um. Etapa on-chain | O plano grátis pode não bastar para criador com muitos tokens |
| P7 | Rastreamento de smart money | Nada | Escopo em [smart money](#sem-número-smart-money) | Pode exigir serviço pago |
| P8 | Integração autorizada com o J7 | Conexão pronta e desligada, testada só com servidor simulado | Conta do Kauan sem carteiras cadastradas, primeiro teste real e decisão sobre a renovação automática do acesso de 12 horas | Preço do feed não documentado. Os termos exigem 18 anos |
| P9 | Auditoria automática opcional por IA | Limpeza do texto, autorização por envio e limite de custo. **Não há código de envio** | Guardar a chave protegida, tela de autorização, envio e revisão de segurança. Desligada por padrão | Pago por uso. Depende de P11 ou de outro provedor |
| P10 | Mudanças no regime de mercado | Nada | Classificar alta, queda e baixa atividade só com dados já conhecidos no momento, e separar resultados por regime. Primeiro como registro. [Validação quantitativa](#validação-quantitativa) | Grátis. Precisa de semanas de dados |
| P11 | Integração opcional com a API da OpenAI | Formato do pedido, nunca testado com a API real | O mesmo de P9 | Paga por uso. Em 26/12/2026, os modelos que consultei na [tabela oficial](https://developers.openai.com/api/docs/pricing) iam de US$ 0,10 a US$ 10 por milhão de tokens de entrada e de US$ 0,50 a US$ 50 na saída, conforme o modelo. Conferir antes |
| P12 | Playwright para validações web autorizadas | Nada | Ferramenta separada, fora do aplicativo, para conferir uma amostra contra páginas públicas. Só em sites que permitam automação, sem contornar bloqueios e sem usar login do Kauan | Código aberto. Não cabe no aplicativo, que é um arquivo só com referências fixas |
| P13 | Alertas externos opcionais | Nada | Avisos de operação, falha e liquidez, desligados por padrão, com o token protegido e fora dos registros | O Telegram é grátis para bots, com [cerca de 1 mensagem por segundo por conversa](https://core.telegram.org/bots/faq) |

**Ordem sugerida:** P1 e P10, que não custam nada. Depois P2 a P6 na etapa on-chain, começando por holders e criador. P8 quando o Kauan autorizar uma conta. P7, P9, P11, P12 e P13 só depois de existir amostra que justifique.

**Vinda dos estudos:** ligar o estudo ao vivo das saídas ([PR 24](https://github.com/ozkauan/bnb-intelligence-agent/pull/24)), que só mede e vem desligado. Com dados reais, decidir se a venda deve usar a leitura do pool na BNB Chain. Isso mudaria o motor e exigiria versão e autorização próprias. É grátis e usa 12 consultas por minuto por posição em um nó público.

Uma proposta sai desta lista quando ganha número de build, critérios de conclusão e autorização.

## Fontes de dados e custo

Consultado em 26/12/2026. Confirmar antes de iniciar cada versão.

| Fonte | Uso | Custo e limite |
|---|---|---|
| [DEX Screener](https://docs.dexscreener.com/api/reference) | Preço, liquidez, volume | Gratuita. 60 por minuto nas rotas de perfis e tendências; o limite das demais precisa ser conferido na página |
| [GeckoTerminal sem chave](https://docs.coingecko.com/docs/keyless-public-api.md) | Pools e histórico de preço | Gratuita, cerca de 5 chamadas por minuto. O próprio serviço não a recomenda para consulta contínua |
| [GoPlus](https://gopluslabs.io/security-api) | Segurança e impostos | Usada sem chave. O plano gratuito publicado tem 150 unidades por minuto, 30 mil por dia e 150 mil por mês; o primeiro pago custa US$ 199 por mês. Falta medir o consumo do agente em 72h |
| [Honeypot.is](https://docs.honeypot.is) | Simulação de venda | Sem chave. A documentação não informa limite. É a fonte com mais timeouts nos registros |
| RPC público da BNB Chain | Reservas, eventos e contratos | Gratuito. Os [nós oficiais](https://docs.bnbchain.org/bnb-smart-chain/developers/json_rpc/json-rpc-endpoint/) aceitam 10 mil consultas a cada 5 minutos, sem `eth_getLogs`. O [intervalo aceito em `eth_getLogs` varia por provedor](https://onfinality.io/en/learn/bsc-eth-getlogs-range-limits-large-scans) e precisa ser medido |
| [BSCTrace via MegaNode](https://www.bnbchain.org/en/blog/migration-guide-bscscan-api-to-bsctrace-api-via-meganode) | Transferências por carteira | Exige chave. [Plano gratuito](https://docs.nodereal.io/docs/pricing-plan) com 10 milhões de unidades por mês. [Custo por consulta](https://docs.nodereal.io/docs/compute-units-cus): 250 para transferências, 300 para holders, 50 para `eth_getLogs` |
| [Etherscan V2](https://docs.etherscan.io/supported-chains) | Histórico de carteiras | **Paga para a BNB Chain** |
| [X](https://docs.x.com/x-api/getting-started/pricing) | Menções | **Paga por uso:** US$ 0,005 por post lido, US$ 0,010 por usuário lido e US$ 0,005 por contagem recente |
| Reddit | Menções | Acesso restrito. Segundo [um fornecedor concorrente](https://data365.co/blog/reddit-api-pricing), não aceita pedidos novos desde 31/10/2026; confirmar com o Reddit |
| Telegram | Avisos da etapa de interface | Condições a conferir |

**Depende de serviço pago:** menções no X. **Pode depender:** histórico longo de carteiras (smart money em 90 dias e criador com muitos tokens), se o plano gratuito do MegaNode não bastar. **Sem caminho gratuito confirmado hoje:** Reddit.

## Critérios antes de sequer discutir dinheiro real

Todos ao mesmo tempo, na mesma coorte:

- [ ] 500 ou mais operações simuladas encerradas
- [ ] 60 a 90 dias de operação
- [ ] 72h sem falha crítica
- [ ] Profit factor líquido acima de 1,5
- [ ] Expectativa líquida positiva
- [ ] Drawdown máximo abaixo de 20%
- [ ] Resultado positivo fora da amostra
- [ ] Resultado positivo com custos elevados
- [ ] Recuperação de falhas aprovada
- [ ] Baixa dependência de uma única operação

Cumprir a lista não garante lucro. Execução real envolve MEV, falhas e impacto que a simulação só aproxima.
