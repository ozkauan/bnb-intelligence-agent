# Hipóteses e experimentos

Atualizado em 02/01/2027. **Nada aqui influencia compras ou saídas.** Uma hipótese só vira regra com amostra suficiente, validação em período separado, autorização e coorte nova.

## Hipóteses

| # | Hipótese | Situação | O que falta |
|---|---|---|---|
| H1 | O agente tem vantagem depois dos custos | **Não comprovada** | Centenas de operações na mesma coorte. Critérios no [ROADMAP](../../ROADMAP.md#critérios-antes-de-sequer-discutir-dinheiro-real) |
| H2 | As regras da 524 melhoram o resultado da 521 | Inconclusiva | Operações reais da 524. Os casos conhecidos são poucos |
| H3 | Entrada maior rende mais | Inconclusiva | Dilui o gas, mas aumenta também a perda. Acima de US$ 15 não cabe no limite atual |
| H4 | Os sete critérios econômicos evitam perdas | Aguarda a 524 publicada, versão E1 | 30 operações em cada grupo |
| H5 | Outro stop, alvo ou trailing é melhor | Aguarda a 524 publicada | 60 operações no desenvolvimento e 30 na validação |
| H6 | Manter uma parcela depois da parcial melhora o resultado | Inconclusiva, fica 50% e 50% (PR 22) | 60 operações no desenvolvimento e 30 na validação. Ajudou nas duas vencedoras da 521 e piorou, na média, as rejeitadas do Shadow que chegaram ao alvo |
| H7 | Ler o pool na BNB Chain a cada passada reduz o atraso da venda | Confirmada **só na simulação** (PR 24): mediana de 25,9 s para 3,4 s em uma queda de 50% em 10 s. Consultar a cadeia só quando a cotação é incerta ajuda pouco | Medição ao vivo. Não se sabe quantas quedas curtas voltam, e a leitura contínua vende mais nelas. Quedas de 1 a 3 s não são evitadas |
| H13 | Um prazo de 35 s resolve a cotação incerta sem consulta extra | **Refutada na simulação** (PR 24): vendeu em falso em 395 de 600 casos quando a cotação errada persistiu | |
| H14 | Confirmar a queda pela BNB Chain só quando ela fica incerta encerra a divergência mais cedo | Confirmada **só na simulação** (PR 24), sem venda falsa a mais. Precisa conferir se o bloco avança: um nó parado anula o ganho | Estudo ao vivo, desligado por padrão |
| H8 | Narrativa social antecipa alta | Sem dados | Fonte social ligada e 30 resultados com controle |
| H9 | O primeiro contrato de um nome é mais seguro | **Refutada como proteção** | A maioria dos primeiros também perdeu a liquidez |
| H10 | O mais antigo ou de maior market cap dura mais | Inconclusiva | 30 disputas em dias diferentes. Havia 10 |
| H11 | As rejeições do agente descartam oportunidades boas | Inconclusiva | Repetir em sessão nova. As regras foram escritas depois de ver os dados |
| H12 | O gas configurado é alto demais | Provável na BNB Chain: a US$ 0,06, está cerca de 13 vezes acima da conta com o gas padrão publicado de 30/12/2026. O valor configurado não mudou | Comparar com transações reais equivalentes. Em rede cheia a diferença some |

### Rodada P0

Medidas sobre cotações gravadas das builds 521 a 526 ou sobre dados sintéticos. **Nenhum estudo novo rodou ainda com a rede real.**

| # | Hipótese | Situação | Evidência ou o que falta |
|---|---|---|---|
| H15 | O colapso de liquidez é retirada de LP, e não venda grande | Inconclusiva. Em 1.819 de 2.012 quedas (90%), preço e liquidez da fonte são compatíveis com retirada | Inferência. Nenhum caso conferido em evento on-chain |
| H16 | Uma retirada parcial avisa antes do colapso | **Refutada** nas cotações: 6 de 2.012 | Leituras a cada 31 s, na mediana |
| H17 | Zero vendas indica rug pull | Inconclusiva. Não vira bloqueio | Vendas lidas na cadeia, com casos legítimos |
| H18 | LP bloqueada ou queimada reduz o colapso | Inconclusiva | Só 6 casos com 99% ou mais. Exige a auditoria da LP ligada |
| H19 | Um aviso mais rápido permitiria vender | Inconclusiva | No caso de referência já não havia liquidez no primeiro aviso. O vigia passa a medir |
| H20 | Mesmo bloco ou mesma corretora bastam para ligar carteiras | **Refutada como regra** | Falsos positivos em teste |
| H21 | Bundles, insiders ou snipers preveem prejuízo | Inconclusiva | Não há dado real |
| H22 | Só escutar o que o programa recebe basta para todos os horizontes de aprendizado | **Refutada**: há preço em 27% dos casos aos 15 min e 26% aos 60 | Uma sessão. Melhorar exige consultas |
| H23 | Já há dados para treinar um modelo confiável | **Refutada** na sessão medida: 2 dias, contra 14 exigidos, e nenhum criador ou família conhecido | Os mínimos do relatório de prontidão. Ver [REVISAO-P1-APRENDIZADO](../../REVISAO-P1-APRENDIZADO.md) |
| H24 | Um modelo simples prevê o colapso da liquidez melhor que uma regra de um corte | Inconclusiva, com sinal a favor em uma sessão | Mais dias, criador e família conhecidos, e o teste ainda fechado. Não mede lucro |

Evidências da P0: [rug pull](../../REVISAO-RISCO-RUG.md), [carteiras](../../REVISAO-CARTEIRAS.md), [acesso e cobertura](../../REVISAO-ACESSO-CADEIA.md) e [aprendizado](../../REVISAO-APRENDIZADO.md).

### Rodada P1, execução simulada

Regras X3 desde a P1.1, que não se misturam com as X1 e as X2. Desligada por padrão, nada publicado. Relatórios: [REVISAO-P1-EXECUCAO](../../REVISAO-P1-EXECUCAO.md) e [REVISAO-P11-CUSTOS](../../REVISAO-P11-CUSTOS.md), que confere a conta com uma referência independente. Os 78 valores do laboratório 43 do Duet foram reproduzidos em C# (`p1.1 custos duet 43`). A proximidade com o estudo 10 na BNB Chain vem de premissas que se cancelam e não confirma nenhum dos dois.

| Hipótese | Situação | O que falta |
|---|---|---|
| O cálculo atual é otimista em US$ 5 na BNB Chain | **Refutada nas premissas publicadas**: cobra 5,96% de ida e volta, contra 2,72% na conta com gas e taxa da rede | Transação real, e saber se haveria taxa de terminal |
| O mesmo custo serve para outras redes | **Refutada**: 16,76% na Ethereum em US$ 5 | |
| O desvio fixo de 1% representa o preço da execução | Inconclusiva, com sinal contra em uma de três operações | 30 operações com preço medido na mesma coorte |
| Várias carteiras no mesmo pool não se afetam | **Refutada na conta**: com três entradas de US$ 100, a média vai de 3,25% para 4,75%, e a última paga 6,24%. Em US$ 5, a média vai de 2,72% para 2,80% | Casos reais |
| US$ 5 na curva da Four.meme custa parecido com um pool | **Refutada**: 20,39% de ida e volta, pela taxa mínima de 0,001 BNB. O agente não compra em curva | Leitura do contrato |

Custo mais exato não é vantagem estatística: H1 continua não comprovada.

### Rodada P1, scanner

Medidas sobre registros da 521 ou simuladas. O candidato ainda não rodou na rede real.

| # | Hipótese | Situação | Evidência ou o que falta |
|---|---|---|---|
| B4 | A página de 20 pools novos perde pools | Inconclusiva | A medição passa a contar as páginas sem linha repetida |
| B5 | Ler a criação dos pools na cadeia antecipa a primeira cotação | Confirmada **só na simulação**: de cerca de 160 s para 45 a 70 s | Quanto a fonte demora para listar um pool novo |
| B6 | Recusados por motivo passageiro são esquecidos | **Confirmada**: só 579 de 1.601 (36%) voltaram ao radar | |
| B7 | Os que passam depois, ou que só o candidato vê, são boas oportunidades | Sem dados | 3 dias e 300 pools comparáveis |

Relatório: [scanner](../../REVISAO-P1-SCANNER.md).

### Rodada P1.1, scanner corrigido

Opção `scanner_corrigido`, desligada de fábrica. Só simulação e registros da 521.

| # | Hipótese | Situação | Evidência ou o que falta |
|---|---|---|---|
| S1 | Baixar a página de pools novos a cada 120 s antecipa a primeira cotação sem pedidos a mais | Confirmada **só na simulação**: mediana de cerca de 120 s para 77 s | Ligar a opção e comparar coortes |
| S5 | O corte de 30 linhas sem liquidez esconde tokens recém-pedidos | Inconclusiva: 126 tokens em condição de ter sido cortados | Não se sabe se a fonte tinha preço |
| S9 | A página de tendência merece o mesmo ritmo | **Refutada**, exploratória: cerca de 1,4% dos que passaram no filtro de mercado | Repetir em amostra nova |

Laboratório 44 do Duet, 31/12/2026: os 17 vetores rodaram no C# e os oito casos falhos se confirmaram na fila experimental da P1. Sete foram corrigidos (regras D2). O V08 sozinho foi recusado, porque contradiz o V07. Três dos defeitos existiam também no scanner corrigido e foram corrigidos (S3). Relatório: [scanner corrigido](../../REVISAO-P11-SCANNER.md).

### Rodada P1, sinais forenses

Regras F1, medidas em 30/12/2026 sobre cotações gravadas da 521: 1.812 pools, com a última sessão separada para a validação. O colapso é o que a fonte mostrou, **sem prova na cadeia**. Nenhum sinal tem 30 grupos independentes de cada lado, e nenhum vira bloqueio.

| # | Hipótese | Situação | Evidência |
|---|---|---|---|
| HF1 | A idade sozinha já explica quase tudo | Compatível: 96% dos pools com menos de 15 min e fim conhecido esvaziaram em duas horas | É a régua de todos os outros sinais |
| HF2 | O mesmo valor inicial de 10 ou mais colapsos avisa | Inconclusiva, a mais promissora: 99%, 3 pontos acima da idade | 12 grupos |
| HF3 | 20 compras e nenhuma venda avisam | Inconclusiva: 7 pontos acima da idade | Um só grupo. Ver H17 |
| HF4 | Volume com cara de artificial antecipa o colapso | **Refutada** nas cotações: pior que avisar sempre | Nos dois períodos |
| HF5 | Queda de liquidez que o preço não explica avisa antes | **Refutada** nas cotações: nenhum acerto em 1.432 quedas | Confirma a H16 |
| HF6 | Risco por tempo de vida ou casos parecidos superam a idade | **Refutada** para pools novos: 0 a 1 ponto | |
| HF7 | Criador, família de código, financiador e compradores em comum avisam | Não medida com dados reais | Ligar os estudos |

Evidência: [sinais forenses](../../REVISAO-P1-FORENSE.md).

## Rodada P1: cotações e saídas

| # | Hipótese | Situação | Evidência ou o que falta |
|---|---|---|---|
| A1 | A detecção de queda na BNB chega a 539 s no p95, como no estudo 27 | **Refutada** no arranjo atual: 41 s sem falhas e 56 s com 30% das consultas perdidas | 1.000 simulações por caso. Minutos só aparecem com fila única sem prioridade ou com a fonte parada |
| A2 | Filas separadas protegem as saídas de uma recusa ao scanner | Apoiada em simulação: p95 de 283 s cai para 41 s | Não ajuda quando a fonte para, recusa a todos ou repete um preço antigo. Conferida com o laboratório 44 do Duet: no limite da fonte, as respostas às saídas vão de 96,6% a 100%. Em recusa curta a todos volta um pouco depois do que hoje. Pronta atrás da opção `filas_saida`, desligada (P1.1). Falta uma coorte própria no uso real |
| A3 | Ler o pool na BNB Chain cobre a queda do DEX Screener | Apoiada em simulação: p95 de 572 s cai para 10 s | Falta a rede real |
| A4 | Salto de preço sem apoio da liquidez é comum | **Refutada**: cerca de 0,1% de 66.055 mudanças | Uma sessão da 521 |

Evidência: [REVISAO-P1-COTACOES-SAIDAS](../../REVISAO-P1-COTACOES-SAIDAS.md) e [REVISAO-P11-SAIDAS](../../REVISAO-P11-SAIDAS.md).

### Rodada P1: redes

Só simulação. Nenhuma rede nova foi consultada de verdade. Evidência em [REVISAO-P1-REDES](../../REVISAO-P1-REDES.md).

| # | Hipótese | Situação | Evidência ou o que falta |
|---|---|---|---|
| P1-E1 | A queda de uma rede prejudica a observação das outras | **Refutada na simulação** | `p1 redes falhas` |
| P1-E2 | O custo da rede inviabiliza operações de US$ 5 na Solana ou na Ethereum | Inconclusiva | Dias de leitura real do custo, somados à taxa do pool e ao impacto |
| P1-E3 | As fontes gratuitas bastam para comparar as três redes | Inconclusiva | Cobertura real por rede. A amostra é só de projetos divulgados |

### Rodada P2: scanner das redes

Evidência em [REVISAO-P2-SCANNER](../../REVISAO-P2-SCANNER.md).

| # | Hipótese | Situação | Evidência ou o que falta |
|---|---|---|---|
| P2-B1 | Uma rede parada prejudica a outra ou as saídas | **Refutada na simulação** | `p2 scanner isolamento`. Em seis horas reais, 56 recusas de um nó da Solana não atrasaram as outras redes nem as saídas. Falta uma parada total |
| P2-B2 | As listas do DEX Screener bastam para a Ethereum | **Refutada** na amostra de 31/12/2026 | Nenhum perfil da rede. Os contratos da Uniswap trazem os mercados novos |
| P2-B3 | Os nós gratuitos aguentam as três redes por dias | Inconclusiva | Seis horas de uso real: o nó 1 da Solana recusou 2% das consultas e voltou em minutos. Falta medir dias. Ver a [seção 19 do relatório](../../REVISAO-RODADA-P2.md#19-dados-sintéticos-replays-e-rede-real) |

### Rodada P1, investigação de cada operação

Regras de leitura, sem amostra para concluir sobre o mercado. Relatório: [REVISAO-P1-OPERACOES](../../REVISAO-P1-OPERACOES.md).

| # | Hipótese | Situação | Evidência ou o que falta |
|---|---|---|---|
| C1 | Os registros atuais bastam para reconstruir uma operação | Confirmada em parte: nove da 521 lidas, três com tudo o que as comparações pedem | Operações da 527 |
| C2 | As perdas além do stop vêm de demora do programa | **Refutada nesses casos**: menos de 2 s do conteúdo novo até a venda. A queda já chegou maior que o limite | A hora em que a fonte mediu o preço não existe |
| C3 | Um trailing da 521 vendeu por uma cópia antiga | Hipótese, um caso | Compatível com a cópia repetida, já corrigida |

As comparações "E se" são só retrospectivas e nunca entram em decisão ou aprendizado.

### Rodada P2.1, hipóteses em Shadow

Em 31/12/2026, em PR rascunho e desligado por padrão. O programa escreve as próprias hipóteses a partir das operações e recusas encerradas de cada rede, e testa cada uma só com oportunidades posteriores. **Nenhuma hipótese foi escrita com dado real ainda.** Detalhes em [REVISAO-P2-HIPOTESES](../../REVISAO-P2-HIPOTESES.md).

| Pergunta sobre o método | Situação | Evidência |
|---|---|---|
| O Shadow refaz as saídas do ciclo de Solana e Ethereum só com o registro | Confirmada **com preços fictícios**: 24 de 24 operações, com menos de 0,5 ponto de distância | Teste `p2 hipoteses ciclo` |
| O acaso aprova uma hipótese sem diferença real | Em 1,0% de 1.500 amostras fictícias, com erro aceito de 2,5% | Teste `p2 hipoteses acaso` |
| 60 contratos bastam para ver uma vantagem pequena | **Refutada**: 5 pontos por oportunidade só são reconhecidos em 18% das vezes, 10 pontos em 64% e 20 pontos em 98% | O mesmo teste. "Sem diferença provada" não quer dizer igual |

## Laboratórios

| Onde | O que compara | Versão | PR |
|---|---|---|---|
| Laboratório › Estratégias | 25 variações contra a original | | 14, no 15 |
| Laboratório › Critérios em teste | 7 filtros econômicos | E1 | 13, no 15 |
| Narrativas › Desempenho social | Preço depois da narrativa, com controle | S1 | 10, no 15 |
| Laboratório › Tamanho da entrada | US$ 5, 10, 15, 25 e 50 | | 16 |
| Laboratório › Risco | Monte Carlo, limites e atrasos | | 19 |
| Narrativas › Concorrentes e Disputas | Contratos com o mesmo nome | R1 | 17 |
| Laboratório › Oportunidades rejeitadas | Qualidade das rejeições | R3 | 18 |
| Laboratório › Evolução | Compara builds, motores, estratégias e coortes, com 20 contratos, 72 h válidas e 3 dias de cada lado no mínimo | | 18 |
| Laboratório › Tamanho da entrada | Diz se há dados para discutir um valor maior. Não muda os US$ 5 | | 18 |
| Configurações › Estudo das saídas, desligado | Atraso da cotação contra a leitura do pool | | 24 |
| Laboratório › Posições vencedoras | 10 formas de vender depois do alvo | | 22 |
| Laboratório › Segurança e dados | Relatórios de rug pull, carteiras, acesso à cadeia e base de aprendizado. Consultas desligadas | | 34 |
| Laboratório › Experimentos › Scanner | Scanner atual contra o candidato, desligado | D1 | P1 |
| Laboratório › Experimentos › Execução | Cada operação com o custo do agente e com o experimental, 12 cenários de US$ 5 a US$ 1.000 e risco somado das carteiras | X2 | Frente D da P1 |
| Laboratório › Segurança e dados | Sinais forenses: cobertura, precisão, avisos falsos, recall e antecedência. Desligado | F1 | P1, frente F |
| Laboratório › Segurança e dados | Preço das posições: períodos sem preço, dúvidas, troca de pool e tempos. Desligado | C1 | rodada P1 |
| Laboratório › Experimentos › Modelos, desligado | Modelos treinados fora do motor contra regras simples, com abstenção e aviso de deterioração | A1 e R1 | Frente G da P1 |
| Laboratório › Experimentos › Redes, desligado | Cobertura, custo e retorno bruto por rede. Cada rede tem a sua coorte, e elas não se somam | O1 | P1, frente E |
| Investigar operação, no Portfólio, e Laboratório › Experimentos › Operações | Uma operação de cada vez: linha do tempo, caixa, causas, replay com futuro oculto. A gravação vem desligada | | Frente C da P1 |
| Replay | Regras do motor sobre capturas | Motor | Publicado |

As versões "R" dos PRs 17 e 18 são independentes e não se comparam. No PR 18, registros R1, R2 e R3 não se somam. A R3 mantém as decisões da R2 e muda nomes e medidas. O PR 16 e o PR 18 têm telas de tamanho da entrada com perguntas diferentes: o 16 refaz as saídas, o 18 só os custos. O PR 17 chama de pool esvaziado menos de 10% da liquidez, e o PR 18, até 1%.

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
- Os estudos do Shadow começam em ondas de duas horas. Queda na taxa por hora não indica defeito (PR 23).
- Preço do Shadow não é execução. Alta depois de uma rejeição não é lucro perdido.

### Rodada P1.1, prontidão

Relatório: [REVISAO-P11-PRONTIDAO](../../REVISAO-P11-PRONTIDAO.md). Nenhuma janela foi registrada, e nada aqui diz que o agente tem vantagem.

| Hipótese | Situação | Evidência |
|---|---|---|
| Escolher o dia de parar aprova estratégias sem vantagem | **Confirmada, em simulação** (30/12/2026) | 2,7% passam com data fixa e 13,4% passariam parando no melhor dia, em 2.000 estratégias de média zero. No mundo do laboratório 45 do Duet, refeito em C#, são 37% parando cedo e 0,2% no fim, em 10.000 janelas |
| Agrupar só por contrato e dia basta para medir a incerteza | **Refutada, em simulação** (31/12/2026) | O limite inferior errava até 13,1%, contra 2,5% prometidos. Com semana e criador, até 5,2%. Ver a [seção 8](../../REVISAO-P11-PRONTIDAO.md#8-laboratório-45-do-duet-o-que-foi-conferido) |
| Uma única grande vitória aprova um motor que perde | **Refutada para a central** (31/12/2026) | 0 em 10.000 janelas, contra 14% só com as dez condições do roteiro |
| As 72 h somadas valem como 72 h seguidas | **Refutada como critério** | Duas respostas separadas, com teste |

### Rodada P2, segurança das redes novas

Relatório: [REVISAO-P2-SEGURANCA](../../REVISAO-P2-SEGURANCA.md). A auditoria roda, mas o efeito dela no resultado ainda não foi medido.

| Hipótese | Situação | Evidência |
|---|---|---|
| Fontes gratuitas provam donos e liquidez na Solana e na Ethereum | **Confirmada, com limite** (31/12/2026) | 15 mercados da Solana e 11 da Ethereum lidos de verdade. Na Ethereum, só tokens com até cerca de 33 horas |
| Oito carteiras com saldo quase igual e 10% da oferta indicam um só dono | **Inconclusiva** | Premissa escolhida antes de qualquer operação |
| Bundles, snipers, insiders, criador e volume repetido avisam de um golpe | **Inconclusiva** (01/01/2027) | Só registrados, sem decidir. Nenhum tem precisão medida, e os do lançamento na Solana não foram vistos em um token real |
| Algum token novo da Ethereum passa pelas regras sem afrouxar | **Ainda não observado** (01/01/2027) | Em 17 mercados reais, os 8 que chegaram à liquidez reprovaram: o dono podia retirar tudo |
| 95% da liquidez presa evita a retirada | **Inconclusiva** | Premissa. Falta comparar com o que aconteceu depois |
