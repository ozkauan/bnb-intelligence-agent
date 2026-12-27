# V7.4, Build 522: integridade das cotações e qualidade das decisões

Documento de entrega para revisão independente. Base: build 521 (`1256e5a`). Continua somente paper trading.

**Mesclar este PR na `main` publica a build 522 para os usuários** e recomeça a validação de 72 horas. O PR fica aberto até o Kauan autorizar, depois da revisão do ChatGPT.

> **Limite principal: tudo foi testado só com dados fictícios e um servidor simulado.** As APIs reais não estavam acessíveis durante o desenvolvimento. O caso Ave foi refeito com os números do diagnóstico, mas não com respostas reais ao vivo.

A coorte muda de `V7.3` para **`V7.4`**, porque quatro regras alteram quando o agente compra (seção 7). As operações antigas continuam `V7.3` e não se misturam às novas nas estatísticas.

## 1. Cotações

O DEX Screener não informa a hora em que o preço foi medido e pode repetir a mesma resposta por 25 a 30 segundos para cada endereço consultado. A 521 tratava a hora de recebimento como hora do preço.

| Problema na 521 | Correção | Grupo de teste |
|---|---|---|
| Cotação antiga do scanner substituía a mais nova do monitor, e o contrário | Cada resposta é comparada com a que está em uso. A comprovadamente antiga é recusada em todos os fluxos | `522 cotacoes`, `522 fluxos de cotacao` |
| Um só horário para tudo | Origem (vazia quando a fonte não informa), pedido, recebimento, primeira vez vista e processamento separados | `522 cotacoes` |
| Repetição contava como preço novo | Conteúdo igual é marcado como repetido. O mesmo preço por mais de 5 min e meio, com negócios no período, vira cotação congelada e deixa de contar como atual | `522 cotacoes` |
| Resposta atrasada passava a valer por chegar por último | Dois pedidos simultâneos são comparados pela hora do pedido | `522 cotacoes` |
| A busca vencia o lote por ter mais liquidez no mesmo par | Vale a resposta mais recente | Caso Ave |
| Todos os lotes recebiam a hora do fim da coleta | Cada resposta tem a própria hora | Caso Ave |

**Quando não dá para saber a ordem:** a origem é tratada como um intervalo, nunca como uma hora inventada. Se há sinal de que a resposta nova pode ser mais antiga, a cotação em uso fica por até 15 segundos, até outra leitura decidir. Se nada indica isso, vale a consulta feita depois, como antes, para não atrasar um stop.

**Custo dessa proteção:** um stop pode esperar uma leitura a mais quando a queda aparece primeiro em uma resposta de ordem incerta, com teto de 15 segundos.

**Registro:** cada recusa e cada cotação congelada entram em `cotacao_integridade`, com os dois preços e a diferença entre eles.

## 2. Confirmação da compra

Nas seis operações históricas, a compra usou a mesma cotação que tinha criado a ordem.

A observação só confirma, e a ordem só executa, com uma cotação que ainda não existia na decisão anterior. A mesma resposta recebida de novo não conta. O replay segue a mesma regra. Testes: `522 confirmacao da compra` e `522 quarentena no replay`.

**Efeito esperado:** mais ordens perdidas. Os prazos não mudaram (90 s de observação e 45 s de fila), mas a fonte pode levar até 30 s para trocar a resposta. O motivo aparece como "Expirou: 45s sem cotacao nova da fonte".

## 3. Quarentena de liquidez

| Tempo sem confirmação | O que acontece |
|---|---|
| Até 5 min | A carteira não compra |
| 5 a 30 min | Continua sem comprar e consulta também a GeckoTerminal |
| Após 30 min | A posição é isolada e conta como **perda total** nos limites. Outras compras voltam só se todos os limites passarem assim |
| Após 24 h | Sinalizada como pendência prolongada |

- O tempo sozinho não isola: é preciso ter uma leitura da fonte há menos de 5 minutos. Depois de um reinício ou queda da internet, a carteira espera.
- Para sair da quarentena são necessárias três leituras positivas em pelo menos 10 segundos **e** saldo no pool confirmado na BNB Chain.
- A GeckoTerminal só informa. Ela não libera nem encerra uma posição.
- Isolar não é vender: não conta como ganho, perda ou operação encerrada.
- O estado fica salvo com a posição. Carteiras da 521 abrem sem conversão.

Testes: `522 quarentena`, `522 quarentena e risco` e `522 quarentena no replay`.

**A validação de 72 h não mudou:** uma posição com liquidez suspeita continua contando como não avaliada.

## 4. Defeitos da seção 3 da REVISAO-521

| Defeito | Situação na 522 |
|---|---|
| 1. Percentual do criador sem validação de faixa | **Corrigido.** Fora de 0 a 100% é desconhecido e bloqueia |
| 2. A leitura do RPC não desfaz a contradição da GoPlus | **Mantido de propósito.** Continua bloqueando e precisa de decisão do Kauan |
| 3. Criador em 0% com 0 ou 1 holder era aceito | **Corrigido.** É desconhecido, a menos que o saldo do criador tenha sido lido na blockchain |
| 4. Estudos Shadow herdados ocupam as vagas | **Corrigido.** Os herdados ocupam no máximo metade das vagas, sem apagar nenhum estudo. Muda a amostra do Shadow, não as compras |

## 5. Carteiras

- O cabeçalho, o portfólio, os limites e a barra inferior leem os números de um só lugar.
- **Acompanhar o agente** vem ligado. Trocar o modo no agente troca a carteira exibida.
- Escolher outra carteira para ver desliga o acompanhamento e deixa um aviso fixo: cabeçalho em âmbar, "Agente: X" e a mesma informação na barra inferior.
- Trocar a exibição **nunca** muda quem compra. Há um teste para isso, e ele falha se a proteção for retirada.
- O patrimônio é conservador: uma posição isolada vale zero, e o valor investido aparece em "Liquidez pendente".

Teste: `522 carteiras`.

## 6. Viabilidade e fichas

### Viabilidade

Usa as fórmulas do próprio simulador: gas, taxa da DEX, impostos, desvio e impacto, na entrada e na saída. Mostra a alta para empatar, para ganhar 5%, 10%, 20% e 30% líquidos, a alta até o alvo, a queda até o stop e quantos acertos são necessários para não perder. Se o imposto ou a liquidez são desconhecidos, não há estimativa.

O cálculo supõe que a liquidez do pool não muda até a saída.

**Critérios em teste (versão E1)**, gravados em Shadow. Nenhuma regra de compra os lê:

| Critério | Recusaria quando |
|---|---|
| Empate distante | Precisa subir mais de 12% para empatar |
| Alvo distante | O alvo exige alta acima de 50% |
| Stop muito perto | Uma queda menor que 8% já aciona o stop |
| Impacto alto | A ordem move mais de 2% do valor |
| Confirmação em queda | O preço caiu 5% ou mais entre a observação e a compra |
| Alta já devolvida | Uma alta de 20% ou mais já devolveu 80% |
| Gráfico espaçado | 12 candles cobrem mais de 24 minutos |

Os limites foram escritos antes de existir qualquer resultado. São hipóteses, não recomendações. **Laboratório › Critérios em teste** só compara com 30 operações encerradas em cada grupo. O mesmo token em várias carteiras não é uma amostra independente, e a tela não corrige isso.

Os três últimos vieram da investigação do caso Ave. Eles descrevem regras de estratégia que **continuam iguais** no motor.

### Fichas

Cada operação encerrada ganha um registro em **Portfólio › Fichas**: motivos, indicadores na entrada, melhor e pior momento, tempo até o pico, liquidez, volume, compras e vendas, custos, resultado e o que aconteceu 5, 15, 30 e 60 minutos depois.

Cada conclusão é marcada como **Comprovado**, **Estimado**, **Hipótese**, **Sem indício** ou **Indisponível**. Só o que sai da conta ou de uma medição é comprovado. "Saída antecipada" é sempre hipótese, porque vender mais tarde também poderia dar um preço pior.

- Operações anteriores à 522 ganham uma ficha parcial, sem inventar o que não foi gravado.
- O melhor e o pior momento são os **observados** nas leituras. Um pico entre duas leituras não aparece.
- Se a fonte falhar depois da venda, aquele horário fica indisponível.
- Uma falha na ficha não impede a venda nem a gravação da carteira.
- O ZIP do diagnóstico ganhou `fichas.csv` e `criterios_em_teste.csv`. A tese escrita à mão pelo usuário não é incluída.

Testes: `522 viabilidade`, `522 fichas` e `522 fichas e falhas`.

## 7. O que muda nas compras

1. Observação e fila exigem uma cotação realmente nova.
2. Uma posição com liquidez suspeita deixa de bloquear a carteira por tempo indeterminado e passa a seguir a quarentena.
3. Criador fora da faixa, ou em 0% com até 1 holder sem confirmação na blockchain, passa a bloquear.
4. Uma cotação congelada não serve para comprar nem para avaliar uma posição.

**Comparação 521 x 522** (`tests/Decisoes.cs`, mesmas entradas e semente fixa): 12.000 tokens em 4 carteiras. As aprovações foram de 344 para 339, e toda diferença é um bloqueio a mais pela regra 3. As 1.954 operações simuladas tiveram o mesmo resultado. Essa comparação não cobre as regras 1, 2 e 4, que dependem do tempo e têm testes próprios.

Uma posição com cotação congelada fica sem avaliação, e a carteira não compra até a fonte voltar a mudar. Um stop também espera essa cotação.

Stop, alvo, valores, perfis, filtros de mercado e custos não mudaram.

## 8. Testes

Linux com Mono, em 27/12/2026.

| Teste | Resultado |
|---|---|
| Suíte completa, 40 grupos | 289.033 verificações, nenhuma falha |
| Caso Ave refeito com os números do diagnóstico | 45 verificações, nenhuma falha |
| Decisões 521 x 522 | Só diferenças mais restritivas, descritas acima |
| Windows | Resultado nas verificações deste PR |

**Os testes detectam os erros?** Nove defeitos foram recolocados de propósito, um por vez, em cópias do código: cotação recusada aceita (três variações), compra com a mesma cotação, hora do pedido ignorada, exibição mudando o agente, quarentena sem leitura atual, criador inválido aceito e empate sem imposto de venda. Na primeira tentativa, uma variação da cotação recusada passou sem ser notada, porque uma segunda proteção a barrava. Um teste direto foi acrescentado, e agora os nove são acusados.

| Falha pedida | Onde está |
|---|---|
| Conexão | `fontes fora do ar`, `522 quarentena`, `522 fichas` |
| Dados incompletos | `522 viabilidade`, `522 fichas` |
| Reinício e recuperação | `522 quarentena`, `522 carteiras`, `522 fichas e falhas` |
| Arquivo ilegível ou disco com erro | `armazenamento`, `522 fichas e falhas` |

## 9. Desempenho

Mesma máquina Linux, tokens fictícios, uma medição por tamanho. Mediana em milissegundos.

| Tokens | Atualizar 521 | 522 | Pintar 521 | 522 | Avaliar 521 | 522 |
|---|---|---|---|---|---|---|
| 100 | 5,7 | 5,8 | 36,9 | 38,9 | 60,4 | 63,2 |
| 1000 | 36,3 | 37,3 | 39,7 | 38,2 | 430,3 | 429,3 |

Depois de 300 trocas de tela, a memória cresceu 757 KB (775 KB na 521), e os recursos gráficos não aumentaram. Diferenças pequenas podem ser ruído. A medição foi feita antes do último ajuste nas cotações, que só acrescenta uma comparação de horário.

## 10. Não validado

- Fontes reais, uso prolongado e o computador do Kauan.
- Frequência real de ordens perdidas por falta de cotação nova.
- Quarentena com um pool que realmente perdeu a liquidez.
- Utilidade dos critérios em teste: ainda não há nenhuma operação real.
- O tempo de 15 segundos e os prazos da quarentena são escolhas iniciais.

## 11. Decisão pendente

**Uma leitura na blockchain pode desfazer a contradição da GoPlus?** Hoje, se a GoPlus diz que o criador tem 100% e a blockchain mostra 0%, o token fica bloqueado. Liberar aumentaria as oportunidades, mas enfraqueceria uma proteção. A recomendação é manter o bloqueio e só medir quantos casos existem.

## 12. Pontos para a revisão

1. `src/77-Cotacoes.cs`: a regra que decide entre nova, repetida, antiga e incerta.
2. `src/78-Quarentena.cs`: condições para isolar e para liberar.
3. `src/24-JanelaMonitor.cs`: `ProcessWatch` e `ProcessPending`.
4. `src/80-Viabilidade.cs`: confirmar que nada em Shadow influencia uma compra.

Capturas com dados fictícios em `docs/interface/`: `41-exibindo-outra.png`, `43-quarentena.png`, `44-viabilidade.png`, `45-fichas.png` e `47-criterios.png`.
