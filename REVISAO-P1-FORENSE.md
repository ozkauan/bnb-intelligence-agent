# Sinais forenses e prevenção de rug pulls

Rodada P1, Frente F. 30/12/2026. Situação: **em revisão, desligado**. Nenhum sinal compra, vende ou bloqueia. Base: `claude/p1-base`. A decisão continua com o hash `10463bed6ef8e08c`.

## Resultado em uma linha

Os sinais novos acertam, mas quase não ganham da regra mais simples. Nas cotações gravadas, 96% dos pools com menos de 15 minutos e fim conhecido perderam a liquidez em até duas horas. Os melhores sinais chegam a 99% ou 100%, mas em poucos grupos independentes. **Nenhum justifica um bloqueio.**

## O que já existia e o que faltava

| Pedido | P0 já tinha | Acrescentado agora |
|---|---|---|
| Reputação de criadores | Contagem de tokens e colapsos por endereço | Taxa puxada para a média geral, vida mediana e intervalo entre lançamentos |
| Histórico de financiadores | Endereço e contagem (exige chave da NodeReal) | Taxa de colapso. Acima de 20 contratos é serviço e não acusa ninguém |
| Famílias de contratos | Nada | Impressão do código, sem endereços, valores da criação e assinatura do compilador; clones; tabela de funções |
| Grupos de carteiras | Ligações dentro de um token | Os mesmos primeiros compradores em tokens diferentes (três ou mais) |
| Concentração de participantes | Concentração de saldo | Concentração do volume, com cada grupo contando como um |
| Volume possivelmente artificial | Ida e volta por carteira, com consulta | Três indícios pelas cotações, e o volume que as mesmas carteiras compraram e venderam |
| Mudança abrupta de liquidez | Retirada lida na LP | Queda que o preço não explica |
| Capacidade de venda | Vendas reais, com consulta | Tempo sem venda nas cotações e mudança da taxa de venda |
| Risco temporal | Nada | Quantos do mesmo grupo de idade, ainda inteiros neste ponto, caíram nos próximos 15 e 60 min |
| Casos parecidos | Nada | Os 25 casos mais próximos. Sem 15 próximos, não responde |

## Peças

| Arquivo | O que faz |
|---|---|
| `src/210-FamiliaCodigo.cs` | Família do contrato e leitor do código, com 8 por pedido e 120 por hora |
| `src/211-LivroCasos.cs` | Livro de casos: cada pool, da primeira cotação com US$ 5 mil até duas horas depois |
| `src/212-SinaisForenses.cs` | Os 17 avisos, regras F1 |
| `src/213-Participantes.cs` | Concentração do volume e primeiros compradores |
| `src/214-MedidorSinais.cs` | Cobertura, precisão, avisos falsos, recall e antecedência |
| `src/215-EstudoForense.cs` | Ligação ao programa |

Fora da faixa da frente mudaram só dois pontos, com uma chamada cada: `src/116` entrega o dossiê de carteiras, e `src/135` avisa dos pools esvaziados, que não voltam como cotação.

## Como cada sinal é medido

- **Caso:** um pool conta uma vez. "Esvaziou" exige duas leituras com 10% ou menos da maior liquidez. "Ficou" exige ainda ter metade perto do fim das duas horas. Todo o resto é **sem fim conhecido** e fica fora da conta, mas aparece na tabela.
- **Pergunta igual para todos:** o pool esvaziou em até duas horas da primeira leitura avaliável?
- **Dois avisos falsos diferentes:** entre os avisos, e entre os pools que ficaram.
- **Antecedência:** do aviso até a última leitura que ainda tinha liquidez. Só conta como útil a partir de 60 s.
- **Grupos independentes:** mesmo nome, criador, família ou valor inicial no mesmo dia é um grupo. Com menos de 30 grupos avisados ou 30 que ficaram, a tabela diz "insuficiente".
- **Prova:** o colapso confirmado por dois operadores é contado em tabela separada. Não há nenhum nos dados gravados.
- **Sem futuro:** um caso só ensina depois da hora em que seu fim foi conhecido. Um teste corta a sequência em três momentos e exige o mesmo resultado até ali.

## O que foi medido

Cotações gravadas pelo programa na build 521: 15 sessões seguidas, 267 mil leituras, 2.565 pools, 1.812 casos. Os limites F1 foram escolhidos na parte antiga e congelados. A parte nova, a última sessão, foi aberta depois. Rótulo: **segundo a fonte de preços**, nunca comprovado na cadeia.

Validação, 704 casos: 572 esvaziaram, 39 ficaram e 93 sem fim conhecido.

| Sinal | Cobertura | Precisão | Sem sinal nenhum | Falsos entre os avisos | Falsos entre os que ficaram | Recall | Recall com 60 s | Antecedência mediana | Grupos avisados |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Só a idade, menos de 15 min | 100% | 96% | 94% | 4% | 64% | 100% | 93% | 329 s | 27 |
| Mesmo valor inicial de 10 ou mais colapsos | 100% | 99% | 94% | 1% | 13% | 84% | 79% | 328 s | 12 |
| Nome de 2 ou mais colapsos | 100% | 97% | 94% | 3% | 28% | 60% | 55% | 328 s | 1 |
| 20 compras e nenhuma venda | 46% | 100% | 90% | 0% | 0% de 29 | 56% | 51% | 209 s | 1 |
| 95% dos negócios de um lado | 53% | 98% | 90% | 2% | 9% | 49% | 44% | 209 s | 3 |
| Dois indícios de volume artificial | 77% | 76% | 93% | 24% | 21% | 5% | 4% | 177 s | 4 |
| Liquidez cai 20% sem o preço explicar | 96% | 0 de 1 | 93% | 1 de 1 | 3% | 0% | 0% | | 1 |
| Risco temporal, 90% em 60 min | 99% | 96% | 94% | 4% | 69% | 100% | 93% | 329 s | 27 |
| Casos parecidos, 90% caíram | 90% | 99% | 98% | 1% | 54% | 96% | 90% | 330 s | 17 |

Recall e "sem sinal nenhum" usam só os casos que aquele sinal pôde julgar. "Sem sinal nenhum" é a precisão de avisar sempre.

**Nenhuma linha tem amostra suficiente.** São muitos pools, mas poucos grupos: a maioria repete os mesmos nomes e valores. Contando cada grupo uma vez, a precisão do melhor sinal fica entre 76% e 100%, e a da idade entre 51% e 84%.

**Não medidos com dados reais:** criador, família de código, financiador, compradores em comum, ida e volta, concentração do volume, LP livre e bundle. As cotações gravadas não trazem esses dados. Há só testes com dados inventados, que provam o cálculo e não a utilidade. O programa passa a medi-los quando os estudos forem ligados.

## Hipóteses

| Hipótese | Resultado | Evidência |
|---|---|---|
| O valor inicial repetido identifica o lançamento de um golpe | Inconclusiva, a mais promissora: 3 pontos acima da idade sozinha nos dois períodos | 12 grupos na validação |
| Nenhuma venda depois de 20 compras indica colapso | Inconclusiva: 7 pontos acima da idade, mas em um só grupo | Repete a H17 da P0 com outra conta |
| Volume com cara de artificial antecipa colapso | **Refutada** nas cotações: precisão abaixo de avisar sempre, nos dois períodos | 43% e 76%, contra 93% |
| Queda abrupta de liquidez avisa antes | **Refutada** nas cotações: nenhum aviso certo em 1.432 quedas julgadas | Confirma a H16. A retirada vem de uma vez |
| O tempo de vida e os casos parecidos melhoram a previsão | **Refutada** para pools novos: 0 a 1 ponto sobre a idade | Quase tudo o que é novo cai |
| Reputação de criador, família e financiador ajuda | Não medida. O estudo 21 do Duet achou ganho de 0,0018 na contagem simples, com intervalo que inclui zero | Exige os estudos ligados |

## Estudos do Duet

Os pacotes originais não estão no projeto. Foi usado só o PDF da revisão, e nenhum código foi copiado.

| Estudo | O que foi aproveitado |
|---|---|
| 20, volume artificial | A combinação de dois indícios. Aqui ela não antecipou colapso |
| 21, criadores | Taxa puxada para a média, em vez de contagem, e família separada para o treino (frente G) |
| 25, sobrevivência | Tempo até o fim, com quem deixou de ser visto tratado à parte |
| 33, baleias | As duas contas de aviso falso |
| 35, ciclo de vida | A categoria "sem fim conhecido" nunca é forçada para um lado |
| 36, casos parecidos | Distância entre casos, com direito de não responder |

## Leituras novas, para a frente G

Regras `F1`, `familia-1` e `participantes-1`. Cada uma leva `KnownAt`, limite e motivo da ausência. As de texto são `familia_codigo`, `familia_funcoes`, `codigo_delega` e `forense_avisos`.

- **Código:** `familia_codigo`, `familia_funcoes`, `codigo_poderes_n`, `codigo_delega`.
- **Cotações:** `volume_giro_x`, `volume_lado_unico_pct`, `volume_ticket_variacao_x`, `volume_indicios_n`, `vendas_ausentes_min`, `venda_taxa_mudanca_x`, `liquidez_do_maior_x`, `liquidez_raiz_x`, `liquidez_saltos_n`.
- **Casos:** `molde_colapsos_n`, `homonimos_colapsos_n`, `risco_tempo_15m_pct`, `risco_tempo_60m_pct`, `semelhanca_colapso_pct`, `semelhanca_distancia_x`, `criador_vistos_n`, `criador_colapso_pct`, `criador_vida_min`, `criador_intervalo_min`, `familia_vistos_n`, `familia_colapso_pct`, `financiador_vistos_n`, `financiador_colapso_pct`, `carteiras_comuns_n`, `carteiras_comuns_colapsos_n`, `forense_avisos`.
- **Carteiras:** `participantes_efetivos_n`, `participantes_maior_pct`, `volume_mesmas_carteiras_pct`.

Elas são publicadas na abertura do caso, aos 1, 5, 15, 30 e 60 minutos, e quando um aviso novo aparece. Nenhuma usa o fim do próprio caso.

## Ligar, desligar e voltar atrás

Em **Configurações**, ligue "Sinais forenses experimentais". Ele não faz consultas. "Famílias de contratos" também exige o primeiro e o "Acesso experimental à BNB Chain". O relatório aparece em **Laboratório › Segurança e dados** depois de ligar. Desligar interrompe o estudo na hora. Os dados ficam em `estudos-cadeia/forense`, separados do histórico: apagar essa pasta só zera o estudo. Reverter o PR não muda nenhum dado do agente.

## Custo

Medido no Linux, com dados inventados no limite de casos.

| O quê | Valor |
|---|---|
| Na tela | 0,2 ms no pior caso para ouvir uma cotação. O resto roda em segundo plano |
| Cada avaliação | 1 ms com as cotações gravadas, 19 ms com 7.300 casos na memória. No máximo uma a cada 30 s por pool |
| Memória | 45 MB com 7.300 casos |
| Disco | 23 MB com 7.300 casos. Limite de 8.000 casos e 60 dias |
| Registros | Cerca de 55 leituras por pool acompanhado |
| Consultas | Nenhuma para os sinais. Família de código: uma pergunta por contrato, até 120 por hora, pela cota dos estudos |
| Código | 61 KB |

## Conferido

- `--decisoes`: 84.076 linhas idênticas às da base, com os estudos desligados e com todos ligados sobre uma cadeia que mente e cai.
- 11 grupos novos de testes em `tests/Forense.cs`: código cortado ou malformado, limite e falha do nó, reinício, disco cheio, linha cortada, relógio que volta, leitura única, plataforma, abstenção, corte no tempo e recursos.
- As assinaturas das funções são recalculadas no teste, e não copiadas de uma lista.
- `Testes.exe --forense <pasta do diagnóstico> <saída> <data limite> [antes]` refaz as tabelas. Só saem totais.

## Limites

- Nunca rodou com a rede real, e o leitor de código só foi testado com nós simulados.
- São 15 sessões seguidas de um só período. O mercado muda, e a parte de validação já tinha sido vista em contagens gerais na P0.
- Nove sinais foram medidos ao mesmo tempo. Um deles pode parecer bom por acaso.
- Só entram pools que o programa viu. Os que ele deixou de acompanhar ficam sem fim conhecido, e isso pode inclinar as contas.
- Uma antecedência de minutos não prova que daria para vender.
- A conta da liquidez pela raiz do preço só vale em pool de produto constante. Em pool V3 ela é imprecisa.
- Famílias iguais dizem que o texto é igual, não quem publicou.
