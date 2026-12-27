# Revisão da build 524, parte 4: laboratório de estratégias

Base: branch `claude/524c-diagnosticos` (PR 12), que já inclui a build 522 (PR 13) e as outras três partes da 524. Item 9 do pedido de 27/12/2026. Não muda o número da build, a coorte nem nenhuma regra do motor.

> **Não mesclar sozinho.** Todo merge na `main` dispara a publicação. Este PR deve entrar junto com os demais da 524, depois da 522 e com autorização do Kauan.

## O que faz

Tela **Laboratório › Estratégias**. Escolhe-se a carteira e a origem das operações, e cada operação é refeita com 26 configurações: a original e 25 variações.

| Grupo | Variações |
|---|---|
| Stop loss | Metade, 75% e 150% do atual |
| Take profit | Metade, 150% e o dobro do atual |
| Trailing stop | Metade, 150% e o dobro do atual |
| Venda parcial no alvo | 0%, 25%, 75% e 100% (a original vende 50%) |
| Perda de momentum | Queda de 5% ou 10% em cerca de 2 minutos, com mais vendas que compras |
| Queda de volume | Volume de 5 min abaixo de 50% ou 25% do volume da entrada, em duas leituras seguidas |
| Entrada | No sinal, sem confirmação; 30 s e 2 min depois |
| Filtro econômico | Custo de ida e volta até 1/3 ou 1/4 do alvo; liquidez a partir de US$ 100 mil |
| Narrativa | Só confirmada; só orgânica provável. A original é a referência sem confirmação |

A lista é fixa e definida antes de qualquer resultado.

| Origem | O que é |
|---|---|
| Oportunidades das capturas | Primeira vez que cada token passou nos filtros da carteira. Expande o Replay |
| Operações encerradas | Compras reais da carteira virtual, com o resultado registrado ao lado do simulado |
| Rejeitadas do Shadow | Tokens recusados que o Shadow acompanhou. Expande o Shadow |

As três listas da tela mostram as configurações, as operações da configuração escolhida e a mesma operação em todas as configurações. Há exportação em CSV.

## Como os resultados são calculados

- São sempre líquidos: gás, taxa, desvio, imposto e impacto na liquidez, com os mesmos cálculos do agente. A coluna **Custos piores** repete tudo com gás +50%, taxa +25% e desvio dobrado.
- Uma decisão só usa cotações já vistas até aquele momento.
- Não entrar vale zero. Posição sem desfecho, lacuna acima de 120 segundos, imposto desconhecido e narrativa sem registro são **sem dados**, nunca zero.
- Cada operação é isolada, sem limites de saldo, de posições ou de perda diária. O total não é o que a carteira teria ganho.

## Proteção contra sobreajuste

1. Os 70% iniciais do tempo são de desenvolvimento e os 30% finais de validação. Operação que cruza a divisa fica fora dos dois.
2. Uma única configuração é escolhida no desenvolvimento, e só ela é conferida na validação. A validação das outras fica oculta na tela e no CSV.
3. Mínimos: 60 operações comparáveis no desenvolvimento, 30 na validação, 10 horas distintas e no máximo 20% sem desfecho. Abaixo disso a tela diz que a amostra é insuficiente.
4. A chance de acaso é calculada agrupando operações da mesma hora. No desenvolvimento, o limite é dividido pelas 25 variações.
5. Rever a mesma validação com mais dados torna o limite mais rígido. O registro fica em `laboratorio-v1.json`.
6. Uma candidata também precisa vencer com custos piores.

O resultado é no máximo “Candidata a nova coleta”. **Nenhum botão aplica a sugestão**, e um teste confirma que parâmetros, carteiras e ordens não mudam.

## Capturas guardadas

O Replay guarda cerca de um dia, pouco para separar dois períodos. A cada 3 horas o laboratório arquiva em segundo plano as capturas dos tokens aceitos por alguma carteira ou acompanhados pelo Shadow, por 14 dias e no máximo 200 MB. O que entra depende só do passado do token, nunca do preço posterior.

Capturas com parâmetros diferentes não se misturam: mudar uma configuração recomeça a amostra.

## Testes

| Teste | Resultado |
|---|---|
| Original do laboratório contra o Replay existente | 600 caminhos aleatórios, mesmo resultado, motivo e venda parcial |
| Corte do futuro em cada ponto | Nada do que já tinha ocorrido muda |
| Cada grupo de variação, com dados ausentes | Sem dados nunca vira saída nem custo baixo |
| Efeito real plantado | Encontrado e confirmado |
| Vantagem só no primeiro período | Recusada na validação |
| Mercados de puro ruído, sem custos | Medição à parte: 13 de 400 viraram candidata (3,3%). A suíte repete 20 |
| Amostra pequena, concentrada em poucas horas ou incompleta | Recusada, com o motivo |
| Narrativa: escrita depois da compra, sessão antiga, arquivo compactado, linha cortada | Não conta ou é avisada |
| Arquivo cortado, queda no meio da gravação, pasta indisponível | Ignorado e avisado; o agente continua |
| Arquivo, memória e mistura dos dois | Mesmo resultado |
| Tamanho e tempo com 25 horas de capturas sintéticas, no Linux | 1,3 MB, 0,7 s para gravar, 0,2 s para ler e 0,6 s para comparar, fora da tela |
| Suíte completa no Linux | Nenhuma falha |
| As quatro partes juntas sobre a 522: suíte completa no Linux e decisões comparadas com a 522 | Nenhuma falha; 84.076 linhas idênticas |
| Decisões comparadas com a 521, antes de juntar a 522 | 84.076 linhas idênticas |

## Limites

- **Só dados fictícios até aqui.** Nenhuma comparação foi feita com capturas reais, e nada aqui indica que uma variação seja melhor.
- Com poucas oportunidades por dia, a amostra mínima pode levar vários dias.
- As capturas de tokens que o agente não acompanha de perto chegam a cada 20 segundos ou mais. Quedas rápidas entre duas capturas não aparecem, e por isso stops curtos podem parecer melhores do que são.
- Na saída, a cotação vale por até 45 segundos no laboratório, contra 15 no agente, porque um token sem posição aberta é capturado com menos frequência. Na compra valem os limites do Replay: 20 segundos para confirmar e 12 para preencher.
- A hora da cotação é a do recebimento. A 522 trata a cotação repetida, e os 600 caminhos foram conferidos também com o motor dela.
- A narrativa depende de `social_tokens.csv` e `social_coverage.csv`, da 523. Sem eles, as duas linhas ficam “Sem dados”.
- As variações mudam uma coisa por vez. Combinações não são testadas, para não multiplicar as tentativas.

## Correções da revisão do ChatGPT (27/12/2026)

### Ponto 3, compra que a 522 recusaria: confirmado

`LabRun.Seek` aceitava a repetição da mesma foto. Agora a ordem espera outra leitura e expira em 45 segundos, como no motor e no Replay. O teste dos 600 caminhos não via o defeito porque a atividade sempre mudava. Ele passou a ter fotos repetidas e leituras atrasadas, e com isso mostrou mais três diferenças, também corrigidas: a compra aceitava leitura com mais de 12 segundos, uma captura podia trazer de volta uma leitura mais antiga, e a suspeita em outro par do mesmo token não impedia a compra.

| Caso GMC | Antes | Agora |
|---|---|---|
| Fila 03:23:55.223 e confirmação idêntica 03:24:00.258 | Laboratório comprava | Laboratório, Replay e regra do motor esperam |
| Mesmo preço, atividade nova | Comprava | Os três compram |
| Nenhuma mudança por 45 s | Comprava | Expira, com o motivo |
| Compra histórica forçada | Reproduzida | Reproduzida, sem mudança |
| Saída com posição injetada: foto do scanner repetida depois de 29,35 s | Trailing, se a foto chegar ao laboratório | O registro de cotações da 522 recusa a foto e a posição continua aberta |
| Queda rápida verdadeira no mesmo instante | Vende | Vende na hora |
| Linha do Shadow às 03:44:16.119 | Não era usada para trás | Nunca preenche uma venda anterior |

O contrato e o par dos testes são fictícios. Só os números de mercado da tabela foram usados. A recusa na saída acontece na entrada das cotações, antes da captura. Capturas da 521 não entram, porque a coorte do motor é outra.

### Ponto 4, imposto desconhecido como zero: confirmado

Uma rejeitada sem imposto de compra virava operação fechada com lucro. Agora falta de imposto de compra ou de venda é “sem dados” em todas as variações, forçadas ou não. Zero verificado continua entrando.

### Ponto 6, cobertura da narrativa: confirmado, lado da leitura

O fim do último estado era a última mudança de qualquer token mais uma hora. Agora a 523 grava `social_coverage.csv` a cada avaliação, e a leitura exige, na mesma sessão, uma linha “Coberta” com até 90 segundos. Só vale o que foi gravado até o momento da compra (`data_utc`).

| Situação | Resposta |
|---|---|
| Vínculo sem mudança por duas horas, fonte ligada | Continua válido |
| Desconexão, sessão encerrada, lacuna, reinício | Desconhecido |
| Token sem registro | Desconhecido, diferente de “sem narrativa” |
| Avaliação às 12:00:00 gravada às 12:00:40 | Só vale a partir de 12:00:40 |

O teste conjunto, com o produtor real da 523, fica na branch de integração.

### Divergência entre GoPlus e RPC

A fonte “Rejeitadas do Shadow” não usa os estudos de divergência registrados pela 522. Se o mesmo token tem também uma rejeição comum, só esta entra, uma vez.
