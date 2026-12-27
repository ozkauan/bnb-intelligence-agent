# Roadmap

Objetivo: descobrir, só com paper trading, se o agente tem vantagem estatística duradoura depois dos custos. Nenhuma etapa inclui carteira real, chave privada ou assinatura de transação.

Atualizado em 26/12/2026.

## Etapas

Ordem sugerida na segunda revisão do ChatGPT. Os números são os previstos: se uma correção urgente usar um deles, os seguintes andam.

| Build | Etapa | No plano original | Situação |
|---|---|---|---|
| 518 | Estabilidade, correções e testes | 516 | Neste PR: [REVISAO-518.md](REVISAO-518.md) |
| 519 | Divisão e organização do código | Requisito geral | Publicada |
| 520 | Interface nova, no formato de terminal profissional | Antecipada a pedido | Este PR, ver UI-REDESIGN.md |
| 521 | Quarentena de liquidez e gestão de posições | Novo | Desenho abaixo |
| 522 | Bundles, insiders, snipers, desenvolvedor e liquidez | 517 | Não iniciada |
| 523 | Smart money | 518 | Não iniciada |
| 524 | Narrativas e inteligência social | 518 | Não iniciada |
| 525 | Backtesting, estatística e validação das estratégias | 519 | Replay adiantado no PR 4 |
| Depois da 525 | Pontuação integrada e interface | 520 | Não iniciada |

O teste de 72h começa assim que a 518 for publicada e corre em paralelo com as versões seguintes. Atualizar o programa durante o teste recomeça a contagem.

Como a validação estatística vem na 525, os sinais das builds 522 a 524 entram **só como registro**. Nenhum vira filtro ou pontuação antes de ser medido.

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
- [ ] PR revisado e mesclado
- [ ] 72h seguidas no Windows com APIs reais, sem falha crítica nem carteira inconsistente

## Build 519: divisão do código

Concluída quando:

- [x] `Agent.cs` dividido em módulos, reunidos em um só arquivo antes de publicar
- [x] Programa gerado igual ao da 518 (só o número da build muda), sem mudança de comportamento nem de coorte
- [x] Todos os testes da 518 passando sobre o código reunido

## Build 521: quarentena de liquidez

Na 518, uma posição com liquidez suspeita e sem confirmação bloqueia novas compras na mesma carteira por tempo indeterminado. É seguro, mas uma posição de US$ 5 pode parar a coleta de resultados por dias. A quarentena ficou para esta versão porque muda o arquivo das carteiras, os limites de risco, o replay e as estatísticas ao mesmo tempo.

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
- **Mesma regra** nas carteiras automáticas, na manual e no replay.
- **Coorte nova**, porque muda quando o agente pode comprar.

Concluída quando estes testes passarem:

- [ ] Reinício durante a investigação e durante a quarentena preserva estado e tempo
- [ ] Liquidez que volta depois da quarentena libera a posição sem registrar perda
- [ ] Quarentena que ultrapassa o limite diário no pior cenário mantém as compras bloqueadas
- [ ] Outras compras voltam após 30 min só dentro de todos os limites
- [ ] Compra manual e automática seguem a mesma regra
- [ ] Replay e agente chegam às mesmas decisões com a mesma sequência
- [ ] Carteiras da 518 abrem sem perda de dados
- [ ] Pendência de 24h é sinalizada, e nada é contado como resultado sem confirmação

## Build 522: inteligência on-chain

- **Reservas do pool lidas na blockchain.** A 518 usa essa leitura, em dois nós, para confirmar pool vazio. Falta usá-la quando o par some da API e em pools sem contrato próprio.
- **Bundles:** compradores nos primeiros blocos, compras no mesmo bloco, mesma origem de recursos, valores repetidos, distribuição e vendas coordenadas, percentual da oferta com grupos possivelmente relacionados.
- **Insiders:** carteiras ligadas ao criador antes do lançamento, transferências indiretas, participação conjunta na oferta e movimentações durante a posição.
- **Snipers:** compradores dos primeiros segundos, percentual comprado, percentual que ainda seguram, pressão potencial de venda e comportamento automatizado recorrente.
- **Desenvolvedor:** transferências e lançamentos anteriores.
- **Liquidez:** LP bloqueada, queimada ou disponível, prazo de desbloqueio, controle pelo desenvolvedor, remoções repentinas, alterações no contrato e diferença entre pool tradicional e liquidez concentrada.

Concluída quando:

- [ ] Cada indicador mostra fonte, bloco, hora e se é comprovado ou estimado
- [ ] Sem dado suficiente, mostra "desconhecido" e nunca reduz o risco
- [ ] Resultado conferido à mão contra um explorador em pelo menos 30 tokens, com acertos e erros documentados
- [ ] Reinício não repete consultas já feitas, e o limite do RPC não atrasa a gestão de posições
- [ ] Os indicadores são só registrados no início. Virar filtro exige evidência da build 525 e coorte nova

## Build 523: smart money

- **Smart money:** base local de carteiras públicas com lucro realizado em 7, 30 e 90 dias, taxa de acerto, profit factor, retorno mediano, drawdown, número de operações, tempo de permanência, entradas antecipadas, tokens problemáticos e dependência de um único acerto. Corretoras, contratos, roteadores e carteiras com pouco histórico ficam de fora ou separados.
- **Convergência:** registrar quando várias carteiras consistentes entram no mesmo token.

Concluída quando:

- [ ] Custo mensal estimado e aprovado antes de usar qualquer fonte paga
- [ ] Cada sinal é gravado com hora e versão, para a build 525 compará-lo com operações sem o sinal
- [ ] Carteiras são escolhidas só com dados anteriores à operação avaliada

## Build 524: narrativas e inteligência social

- **Fontes possíveis:** X, comunidades públicas do Telegram, Reddit, notícias, Four.meme, tendências do DEX Screener e contas públicas do ecossistema BNB, sempre com acesso autorizado.
- **Narrativas:** crescimento de menções em 5, 15 e 60 minutos, autores únicos, velocidade, mensagens repetidas, token original e cópias, e relação entre menções e volume.
- **Estágio:** Emergente, Acelerando, Consolidada, Saturada ou Decadente.

Concluída quando:

- [ ] Custo mensal estimado e aprovado antes de usar qualquer fonte paga
- [ ] Cada sinal é gravado com hora e versão, para a build 525 compará-lo com operações sem o sinal
- [ ] O agente funciona normalmente sem nenhuma fonte social

## Build 525: backtesting, estatística e validação

O PR 4 já trouxe para o replay observação, fila, saídas dinâmicas, limites de risco, dia local e último imposto conhecido. Falta:

- **Execução:** latência, falha de transação, gas variável, ordem parcial quando o modelo permitir, impacto na liquidez e períodos sem dados, com cenários de custo maior.
- **Histórico:** guardar e ler mais do que as capturas que cabem na memória.
- **Estatísticas:** taxa de acerto, profit factor, expectativa, retorno mediano, payoff, drawdown máximo, MAE, MFE, Sharpe, Sortino e intervalo de confiança.
- **Monte Carlo:** faixa provável de resultado e drawdown em outras sequências das operações.
- **Dependência:** resultado sem a melhor operação e sem as cinco melhores.
- **Aprendizado:** desempenho por market cap, idade, horário, concentração de holders, narrativa e estratégia, e quais filtros eliminam oportunidades boas ou deixam passar ruins. O agente só sugere alterações, testadas separadamente, com a estratégia original preservada para comparação.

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

## Depois da 525: pontuação integrada e interface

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

## Fontes de dados e custo

Consultado em 26/12/2026. Confirmar antes de iniciar cada versão.

| Fonte | Uso | Custo e limite |
|---|---|---|
| [DEX Screener](https://docs.dexscreener.com/api/reference) | Preço, liquidez, volume | Gratuita. 60 por minuto nas rotas de perfis e tendências; o limite das demais precisa ser conferido na página |
| [GeckoTerminal sem chave](https://docs.coingecko.com/docs/keyless-public-api.md) | Pools e histórico de preço | Gratuita, cerca de 5 chamadas por minuto. O próprio serviço não a recomenda para consulta contínua |
| GoPlus e Honeypot.is | Segurança e impostos | Já usadas sem chave. Limites atuais não conferidos |
| RPC público da BNB Chain | Reservas, eventos e contratos | Gratuito. Os [nós oficiais](https://docs.bnbchain.org/bnb-smart-chain/developers/json_rpc/json-rpc-endpoint/) aceitam 10 mil consultas a cada 5 minutos, sem `eth_getLogs`. O [intervalo aceito em `eth_getLogs` varia por provedor](https://onfinality.io/en/learn/bsc-eth-getlogs-range-limits-large-scans) e precisa ser medido |
| [BSCTrace via MegaNode](https://www.bnbchain.org/en/blog/migration-guide-bscscan-api-to-bsctrace-api-via-meganode) | Transferências por carteira | Tem plano gratuito e exige chave. Limites a conferir |
| [Etherscan V2](https://docs.etherscan.io/supported-chains) | Histórico de carteiras | **Paga para a BNB Chain** |
| [X](https://docs.x.com/x-api/getting-started/pricing) | Menções | **Paga por uso:** US$ 0,005 por post lido, ou US$ 5 a cada mil |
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
