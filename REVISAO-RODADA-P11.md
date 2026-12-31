# Rodada P1.1: confiabilidade operacional e integridade financeira

31/12/2026. Sobre a [rodada P1](REVISAO-RODADA-P1.md) (PR 46, `5c98c35`), que continua intocada, assim como o PR 37. Paper Mode. **Nada foi mesclado, publicado ou instalado, nenhum dado do usuário foi lido ou alterado e a rodada não tem número de build.** O 528 que aparece no código é o da versão de transição, no [PR 57](https://github.com/ozkauan/bnb-intelligence-agent/pull/57). Revisada pelo Claude em 31/12, no lugar do ChatGPT: o resultado está na [seção 14](#14-revisão-do-claude).

Este é o relatório único para a revisão. O detalhe de cada frente está no relatório dela, citado na seção 2.

## 1. Resumo executivo

- **As cinco frentes estão implementadas e integradas no [PR 47](https://github.com/ozkauan/bnb-intelligence-agent/pull/47), em rascunho.** Ele é o único candidato a merge da rodada.
- **Com as opções desligadas, as decisões são idênticas às da 527**: 84.076 linhas, com e sem os estudos. A coorte e a observação acumulada continuam.
- **O que muda decisões vem desligado**, em duas opções: `filas_saida` e `scanner_corrigido`. Ligar qualquer uma abre uma coorte própria e grava cada diferença.
- **Uma exceção, pedida pelo Kauan:** a proteção financeira fica sempre ativa. Ela só age quando a carteira não pode ser provada.
- **Os laboratórios 43 a 47 do Duet foram lidos, e o que se aplica foi repetido em C#** (seção 6). Eles acharam defeitos que nós não tínhamos visto, e todos os confirmados foram corrigidos.
- **Integridade:** seis falhas confirmadas na base e corrigidas, mais quatro achadas com o laboratório 46. A mais grave perdia uma venda feita com o disco recusando gravação.
- **Saídas:** o 429 do scanner calava o monitor das posições. Com a opção ligada, a detecção de uma queda cai de 283 s para 41 s no p95, em simulação.
- **Scanner:** a página de pools novos passa a vir a cada 120 s, e não de 180 a 240 s, sem mais consultas. A primeira cotação cai de cerca de 120 s para 77 s na mediana, em simulação. Os 17 vetores do Duet rodaram em C#: os oito falhos se confirmaram, sete foram corrigidos e um, em parte.
- **Custos:** 12 defeitos ou lacunas no simulador do PR 39, todos corrigidos. Os 78 valores do Duet conferem no C#. A fórmula do motor também confere.
- **Prontidão:** nova aba em Diagnósticos, com critérios e janelas registrados antes. O laboratório 45 mostrou que a nossa margem de erro era otimista, e os critérios foram para a versão 2. Hoje a resposta é **dados insuficientes**.
- **Nada rodou com a rede real**, e **nenhum resultado mostra vantagem**. O ambiente de desenvolvimento não alcança as fontes.

## 2. PRs e commits

Os PRs das frentes existem para revisão por assunto. **O GitHub os mostra como "mesclados" porque o conteúdo deles entrou na branch de integração do PR 47.** Nada foi para a `main`.

| Frente | PR | Commits integrados | Relatório |
|---|---|---|---|
| A, integridade financeira | [49](https://github.com/ozkauan/bnb-intelligence-agent/pull/49) e [55](https://github.com/ozkauan/bnb-intelligence-agent/pull/55) | `eafa35c` e `0e6909b` | [Integridade](REVISAO-P11-INTEGRIDADE.md) |
| B, saídas | [48](https://github.com/ozkauan/bnb-intelligence-agent/pull/48) e [53](https://github.com/ozkauan/bnb-intelligence-agent/pull/53) | `7737d46` e `19b2d42` | [Saídas](REVISAO-P11-SAIDAS.md) |
| C, scanner | [52](https://github.com/ozkauan/bnb-intelligence-agent/pull/52) e [56](https://github.com/ozkauan/bnb-intelligence-agent/pull/56) | `52e3cae` e `b81462f` | [Scanner](REVISAO-P11-SCANNER.md) |
| D, custos | [50](https://github.com/ozkauan/bnb-intelligence-agent/pull/50) e [54](https://github.com/ozkauan/bnb-intelligence-agent/pull/54) | `9d01f5c` e `93728ed` | [Custos](REVISAO-P11-CUSTOS.md) |
| E, prontidão | [51](https://github.com/ozkauan/bnb-intelligence-agent/pull/51) | `10c0356` e `cc282d9` | [Prontidão](REVISAO-P11-PRONTIDAO.md) |
| **F, base e conjunto** | [**47**](https://github.com/ozkauan/bnb-intelligence-agent/pull/47) | `claude/project-thread-0xb81h` | Este documento e os [contratos](docs/memoria/CONTRACTS-P11.md) |

A ordem até a `main` é uma pilha: PR 57 (build 528, já publicada em 31/12), depois PR 46, depois PR 47. O PR 47 já traz a `main` com a 528 e contém o PR 46.

## 3. O que passou a existir

| Frente | Implementação | Ligada de fábrica | O que não faz |
|---|---|---|---|
| A | Diário por carteira, gravado antes do arquivo principal, recuperação do que falta, conferência na abertura e em cada gravação, bloqueio de novas entradas sem prova, pasta de evidências e tela para liberar | Sim, sem opção | Não impede uma saída que possa ser gravada. Não corrige sem guardar os originais |
| B | Pausa e cota separadas por uso: saídas, ordens, scanner, estudos, outras redes. Soma de até 60 consultas por minuto | Não (`filas_saida`) | Não resolve recusa a todos, fonte fora do ar nem preço congelado |
| B | Medida de p50, p95 e p99 da idade das cotações e da detecção de quedas | Sim, sem consultas | Não decide |
| C | Página nova a cada 120 s, relógio por página, retorno dos recusados por motivo passageiro, um endereço por vaga, sem perder o token quando o pedido falha | Não (`scanner_corrigido`) | Não muda filtro, segurança nem número de consultas |
| D | Referência em números inteiros, simulador com regras X3, contagem de ordens que a rede reverteria e conta refeita de cada operação encerrada | A conta refeita, sim. O simulador continua desligado | Não muda saldo nem custo do motor |
| E | Aba Prontidão, com critérios em 12 áreas, janelas de 60, 75 ou 90 dias registradas antes e julgadas uma vez | A tela, sim. Nenhuma janela foi registrada | Não autoriza nada e não mostra percentual geral |

A entrada continua em US$ 5. Nenhum stop, alvo, limite, perfil ou bloqueio mudou.

## 4. Defeitos e hipóteses

### Confirmados no programa publicado

| Defeito | Causa | Situação |
|---|---|---|
| Fechar durante uma falha de gravação perdia a última venda, e a posição voltava aberta | O fechamento não gravava durante a espera de 20 s | Corrigido |
| Uma cópia antiga da carteira era aceita como atual, o que permitia vender duas vezes e recomprar o token | Nada fora do arquivo dizia qual era a última operação | Corrigido. Sem prova, bloqueia entradas |
| Uma queda entre as duas gravações de uma venda parcial reiniciava o trailing | Duas gravações para um fato | Corrigido |
| Quantidade errada na posição passava sem aviso | A conferência via só caixa e resultado | Corrigido |
| Exceção no meio de uma venda creditava o caixa sem registrar a venda | Ordem dos passos. Só com falha forçada | Corrigido |
| Dois danos no mesmo segundo paravam a simulação | Nome de arquivo repetido | Corrigido |
| Um 429 do scanner cala as saídas, no DEX Screener, na GoPlus e nos nós da cadeia | Uma pausa por servidor para o programa inteiro | Corrigido **atrás da opção** |
| O monitor espera até 12 s por uma resposta | Limite de tempo comum a todos | 4 s, atrás da opção |
| A página de pools novos vem a cada 180 a 240 s | A resposta da memória reiniciava a espera | Corrigido **atrás da opção** |
| Um pedido sem resposta apaga até 30 tokens do radar, e uma página que falha leva junto o que tinha trazido | Falha tratada como lista vazia | Corrigido atrás da opção |
| Recusados por motivo passageiro são esquecidos. Só 36% voltaram ao radar | Não havia memória deles | Corrigido atrás da opção |
| O aviso aos estudos e a linha do registro saíam antes de a operação entrar na carteira | Ordem dos passos (A1 do laboratório 46) | Corrigido |
| Fechar com a gravação recusada deixava no histórico permanente uma venda que a carteira não tinha, e a sessão como bem encerrada | A4 do laboratório 46 | Corrigido |
| Um arquivo novo e completo, com a troca interrompida, era ignorado | A5 do laboratório 46. **Que o Windows chegue a esse estado segue sem prova** | Corrigido |

### Confirmados no que ainda não foi publicado

- **Simulador do PR 39:** 12 defeitos ou lacunas. O maior ignorava a taxa mínima da curva da Four.meme: US$ 5 custam 20,39% de ida e volta, e não 4,17%. Outro mostrava lucro numa retirada de liquidez, só na coluna do limite "o impacto fica no pool".
- **Relatório da P1, comparação com o estudo 10:** a proximidade na BNB Chain vem de duas premissas que se cancelam, e não confirma nenhum dos dois. Texto corrigido.
- **Fila experimental do scanner da P1:** os oito casos falhos do laboratório 44.
- **Queda na primeira compra de uma carteira**, depois do diário e antes do primeiro arquivo, parava a simulação. Defeito do próprio diário, corrigido.
- **Relatório da P1, custos:** três carteiras de US$ 100 pagam 4,75% em média. Os 6,24% são da última. Texto corrigido.
- **Relatório da P1, recusas:** 78 das 79 recusas da GeckoTerminal vieram de uma build antiga, sem limitador. Com o atual houve uma em cerca de 1.630. O limite do motor continua em 6, e a recomendação de reduzir para 5 perdeu o motivo.

### Achados na integração

| Defeito | Correção |
|---|---|
| A prontidão comparava a conciliação financeira com a estratégia da janela, e a evidência traz a carteira. Uma conta reprovada podia ficar de fora | Corrigido pela frente E em `10c0356`, com teste |
| O teste do atualizador lia os dados da versão nova com o leitor da transição, que não conhece a prova do código novo | A versão grande é lida por ela mesma. A volta passou a exigir a coorte exata da transição |
| Um teste das saídas herdava um pool deixado por outro no servidor simulado | Servidor limpo antes de cada caso. Só teste |
| O teste de passagem entre versões não fazia a comparação com o histórico permanente, que o programa faz ao abrir a janela | O teste passou a fazê-la, com um controle: uma carteira antiga no lugar da atual precisa ser recusada |

### Refutados

- Operação duplicada por duas janelas abertas: o programa já impede a segunda.
- Resposta inválida gera venda falsa.
- Filas separadas descobrem um preço congelado.
- O corte de 75 pools esconde candidatos: o máximo visto foi 44.
- A fórmula de custo do motor está errada: ela difere da referência em até 0,013% em US$ 5.
- O motor é otimista em US$ 5, nas premissas publicadas para pools V2.

### Inconclusivos

- O corte de 30 linhas sem liquidez esconde tokens recém-pedidos.
- Ver tokens antes, ou vender durante a pausa, melhora o resultado. Só uma coorte própria responde.
- O agente tem vantagem depois dos custos.

## 5. Equivalência e diferenças

### Opções desligadas

| Item | 527 | P1.1 |
|---|---|---|
| Decisões com entradas fixas | 84.076 linhas | Idênticas, sem estudos e com todos ligados |
| Chave da coorte | V7.4 | Igual, caractere por caractere |
| Hash da parte que decide | `10463bed6ef8e08c` | `a1e2ab0af3f1c33d`, com prova registrada a partir da 525, 526 e 527 |
| Hash da contagem das 72 horas | `18823eeb06489e39` | O mesmo |
| Entrada, stops, alvos, limites e perfis | | Os mesmos |

O hash mudou porque arquivos do motor mudaram: a gravação da carteira, o ponto em que cada parte declara seu uso, o momento do aviso aos estudos e o código das opções. **A equivalência vale para entradas fixas.** A mesma sessão simulada com servidor hostil também terminou com a mesma carteira, nas três voltas do teste conjunto.

### Opções ligadas

`--decisoes-motor`, com as duas: **só a linha `CHAVE` muda**. Regras e contas são as mesmas. O que muda é quando uma posição é avaliada e quais tokens aparecem. Cada diferença vai para `motor_experimental.csv`.

| Opção | Situação | Hoje | Com a opção |
|---|---|---|---|
| `filas_saida` | Sem falhas, fonte fora, resposta inválida ou preço repetido | | As mesmas operações |
| | Queda que continua durante a pausa do scanner | Vende depois, a 0,20 | Vende na passada seguinte, a 0,70 |
| | Queda que volta durante a pausa | Não vende | **Vende a 0,50** |
| | Alta durante a pausa | Não realiza | Realiza metade no alvo |
| | Ordem em fila durante a pausa | Expira | É preenchida, se tudo ainda aprovar |
| | Resposta com mais de 4 s | Espera até 12 s | Desiste e pergunta de novo |
| | Cota do minuto esgotada | Pergunta | Quem vem depois espera |
| `scanner_corrigido` | Página de pools novos | A cada 210 s | A cada 120 s |
| | Token já visto, sem resposta ou recusado por motivo passageiro | Some | Fica sem cotação válida, ou volta por até uma hora |
| | Página de tendência | No ritmo da outra | A cada 30 min |

São quatro combinações e quatro coortes. Voltar a uma combinação volta à coorte dela, e nenhuma soma tempo ou amostra com outra. Trocar uma opção pausa o Auto Paper e cancela as filas.

**Uma diferença não fica gravada:** o scanner corrigido não anota um token que ainda não viu. Na comparação, foram 30 de 37 avaliações feitas só pelo atual, todas com atraso de no máximo uma página.

## 6. Laboratórios 43 a 47 do Duet

O pacote chegou completo, com as somas conferidas. **Nenhum C# dele tinha sido compilado antes.** Aqui o que se aplica rodou contra o programa de verdade, primeiro sem mudar nada e depois com a correção.

| Laboratório | O que foi repetido em C# | Resultado |
|---|---|---|
| 43, custos | 78 valores, R1 a R8 | Iguais no PR 39 e na integração anterior. Depois da correção, 72 iguais e 6 diferentes de propósito, todos do R4 |
| 44, scanner | 17 vetores | 9 passavam e 8 falhavam, como relatado. 7 corrigidos e 1 em parte |
| 44, saídas | Pausas, cotas e posições abertas | Confirmado. No limite da fonte, as respostas às saídas vão de 96,6% a 100% com a opção |
| 45, prontidão | Gerador de coortes, com 10.000 janelas por mundo fictício, e os casos do verificador que se aplicam | O gerador reproduz os números dele. Cinco falhas nos nossos critérios, corrigidas na versão 2 |
| 46, queda na venda | 4 regressões, 12 contas, 16 sequências e 48 reaberturas | As 4 falham na 527 e no PR 46. Agora passam |
| 47, avisos no celular | Nada. Não há o que corrigir no programa com ele | Fica no roteiro, etapa D5. O que servia à prontidão já existia |

### Os oito casos falhos do scanner

Eles são da **fila experimental da P1**, um estudo desligado que não entrega nada ao motor.

| Vetor | Defeito | Situação | No scanner corrigido, que o motor usaria |
|---|---|---|---|
| V08 | Pool listado aos 300 s só era cotado 160 s depois | **Em parte.** Corrigido com outros pools na fila. Sozinho, continua: a letra dele contradiz o V07 | Existia. Corrigido |
| V10 | Uma recusa da fonte alongava a espera | Corrigido | Existia. Corrigido |
| V11 | Token que volta com pool novo depois de um caso encerrado | Corrigido | Existia. Corrigido |
| V12 | Volta depois de perder a liquidez | Corrigido | Não existe. Teste novo |
| V13 | Migração com o caso aberto | Corrigido | Não existe. Teste novo |
| V14 | Estudo cheio esquecia o pool sem vaga | Corrigido | Não existe. Teste novo |
| V16 | Pool recusado pelo filtro não era relido | Corrigido | Não existe. Teste novo |
| V17 | A comparação escondia que a fila chegou depois | Corrigido | Não se aplica |

As duas perdas sem vetor, pool fora das fábricas V2 e V3 e par com moeda desconhecida, foram **recusadas de propósito** na leitura da cadeia. Esses pools entram pela página do scanner.

### Defeitos do laboratório 46

| Item | Conclusão |
|---|---|
| A1, aviso antes da gravação | **Confirmado, e ainda aberto na nossa integração.** Corrigido |
| A3, pico da venda parcial | Confirmado. Já estava corrigido |
| A4, fechar com gravação recusada | Confirmado. A perda já estava corrigida, e o histórico permanente e o fim da sessão foram corrigidos agora |
| A5, arquivo temporário completo | Confirmado no código e corrigido. Que o Windows chegue a esse estado segue sem prova |
| A6, volta à cópia sem comparar | Confirmado. Já estava corrigido, menos na primeira abertura, corrigida agora |
| A2 e até 150 s das 72 horas | Confirmados como limites do desenho. A contagem erra para menos |

### Prontidão, laboratório 45

| Falha confirmada nos nossos critérios | Correção |
|---|---|
| A margem só agrupava por contrato e dia. Prometia errar 2,5% e errava até 13,1% com perdas dependentes | Agrupa também por semana e criador, e vale o pior. O erro cai para até 5,2%, **ainda acima do prometido** em três mundos |
| Intervalo que inclui zero aparecia como reprovação | Aparece como insuficiente |
| Muitas operações sem desfecho ainda permitiam concluir | Acima de 5%, não conclui |
| Operação sem o custo recalculado sumia da soma, e operação de outra coorte ficava de fora sem aviso | A primeira conta como perda total. A segunda impede a aprovação |
| O tempo parado pelo limite de queda contava como agente ligado | Deixou de contar. O limite não mudou |

- **Aprovação por engano com a central inteira:** no máximo 3,0% das janelas, no pior mundo fictício. Quem segura quase tudo é o PF acima de 1,5.
- **Dez tentativas seguidas** chegam perto de 10% no pior mundo, por estimativa. O teto de 5% para a soma só vale sem dependência forte.
- **O preço da exigência:** uma vantagem real de 5% por operação passa em 15% das janelas, e uma de 10%, em 83%. "Insuficiente" não prova falta de vantagem.

### O que não aceitamos dos laboratórios

- **A diferença do R4 atribuída à taxa do pool.** Dos 0,11 ponto em US$ 500, a taxa explica 0,022. O resto é o desvio fixo, que é um preço pior, e não dinheiro no pool.
- **Os percentuais de cobertura do 44**, que usam atrasos da Solana e da Ethereum. O próprio Duet avisa isso.
- **Encurtar os cerca de 10 minutos de silêncio do estudo depois de um 429.** Ele cede a fonte às posições de propósito.
- **Exigir lucro "sem as cinco melhores", do 45.** A vitória isolada de 6.000% engana 14% das janelas nas dez condições do roteiro e nenhuma em 10.000 na nossa central. O critério novo não reduziria o erro medido.
- **Custos multiplicados por 1,5, do 45.** Mantivemos a conta por operação, com rede cheia e uma tentativa perdida.
- **As 3.795 execuções do 46 como prova do aplicativo.** Elas são de um modelo em Python. O que vale aqui são os testes em C#.

## 7. Medidas

Todas de simulação. As falhas são postas no pior momento, e não na frequência real.

**Detecção de uma queda de 50%**, em segundos, p50 / p95 / p99, 1.000 simulações por linha:

| Falha | Hoje | `filas_saida` |
|---|---:|---:|
| Nenhuma | 26,5 / 41,4 / 44,8 | iguais |
| 429 ao scanner, 60 s | 35,0 / 56,7 / 59,9 | 26,5 / 41,4 / 44,8 |
| 429 ao scanner, 300 s | 179,8 / 283,3 / 296,7 | 26,5 / 41,4 / 44,8 |
| 429 ao scanner e 30% sem resposta | 185,0 / 287,6 / 302,9 | 27,7 / 44,3 / 50,8 |
| Preço congelado por 120 s | 119,8 / 122,1 / 122,4 | iguais |
| Fonte fora por 120 s | 60,3 / 114,4 / 119,3 | 59,8 / 114,1 / 119,0 |
| 429 a todos, 300 s | 180,1 / 285,2 / 296,7 | 180,3 / 285,5 / 296,8 |

**Idade do preço** com 429 ao scanner por 300 s: de 135,9 / 298,6 / 320,9 para 26,6 / 41,6 / 45,2.

**Scanner**, mesmos mercados, mesma janela e mesmo orçamento, em segundos até a primeira cotação:

| Cenário | Hoje, mediana e p95 | Corrigido | Só o atual viu | Só o corrigido viu |
|---|---:|---:|---:|---:|
| Normal | 123 e 228 | 77 e 134 | 0 | 367 |
| Cheio, 480 pools por hora | 97 e 182 | 79 e 133 | **48** | 1.491 |
| 10% das páginas falham | 128 e 261 | 76 e 136 | 0 | 398 |

No cenário cheio, 3 dos 48 perdidos passariam no filtro de mercado. Em 3.816 avaliações do mesmo token no mesmo instante, os três perfis responderam igual nas duas versões.

**Custo de ida e volta**, PancakeSwap V2 de US$ 50 mil, preço parado:

| Entrada | Motor | Uma carteira | Média de três | Última |
|---:|---:|---:|---:|---:|
| **US$ 5** | 5,96% | 2,72% | 2,80% | 2,88% |
| US$ 100 | 4,43% | 3,25% | 4,75% | 6,24% |
| US$ 1.000 | 10,62% | 9,61% | 21,21% | 32,01% |

## 8. Testes

| Prova | O que cobre |
|---|---|
| `Testes.exe`, ou `--parte 1/3` a `3/3` | Suíte completa. No Windows, a cada push |
| `--so "p1.1 "` | Os grupos da rodada. São 69 |
| `--so "p1.1 conjunto"` | As cinco frentes juntas, oito grupos: motor igual, evidências, carteira bloqueada, disco cheio com 429, scanner no limite com saída aberta, coortes, 5 GB e telas |
| `--decisoes`, `--decisoes-estudos` e `--decisoes-motor` | Seção 5 |
| `--consumo 60` | Seção 10 |
| `--cotacoes pasta 1000` e `--scanner-comparacao saida.csv` | Refazem a seção 7 |
| `python3 tests/referencia/custos.py` | Refaz os 28 casos de custo |
| `tests/atualizador/Testar.ps1 -Grupo p1` e `-Grupo real` | Seção 9 |

| Resultado | Onde | Situação |
|---|---|---|
| Suíte e autoteste, commit final | Windows | Na descrição do [PR 47](https://github.com/ozkauan/bnb-intelligence-agent/pull/47) |
| Atualizador, dez grupos | Windows | Idem |
| Cada frente sozinha | Windows | Todas aprovadas, com cerca de 353 mil verificações cada |
| Decisões do conjunto | Linux e Windows | Idênticas às da 527 |

Nenhum teste foi pulado ou enfraquecido. **Estes mudaram de propósito**, e merecem conferência:

- `armazenamento` esperava uma instalação nova depois de apagar a carteira e as cópias. Com o diário inteiro, agora a carteira volta. O teste cobra a volta e depois apaga todos os vestígios.
- `p1 cotacoes filas` media as filas F1 da P1. As regras F2 têm reservas próprias, e o grupo foi reescrito para elas.
- `p1 execucao no programa` entregava ao estudo uma cotação já classificada, o que o programa nunca faz. Agora ela passa pelo caminho real.
- `p1 execucao conta` exigia o defeito da rede cheia mais barata.
- Dois testes da prontidão desta mesma rodada esperavam "não atende" com zero dentro do intervalo. Agora esperam "insuficiente". Nenhum dos dois estados aprova.
- `p1 execucao risco somado` exigia a soma sem a taxa que fica no pool.

## 9. Migração, recuperação e atualizador

O caminho 527, P1.1, transição, 527 e P1.1 foi feito com o código real de cada versão e dados fictícios. No Windows ele passa pelo atualizador distribuído.

| Passo | Resultado |
|---|---|
| 527 ou 526 para a P1.1 | Saldo, posições, operações, coorte, tempo acumulado e 5 GB iguais. O diário nasce na primeira abertura |
| Ligar as duas opções | Outra coorte. Desligar volta à anterior |
| Voltar à transição | Ela ignora as opções e não toca no diário |
| A 527 vende a posição | A P1.1 reconhece a venda ao voltar, uma vez só, e comprova a carteira |
| Carteira antiga no lugar da atual, sem diário | Recusada: o histórico permanente mostra a venda que falta, e as entradas esperam |
| Queda no meio da instalação | A versão anterior continua funcionando |

**Um limite da volta:** a transição não conhece a prova de equivalência de um código feito depois dela. Ao voltar da P1.1, ela abre a coorte do próprio código, e as 72 horas **seguidas** recomeçam. O tempo da primeira coorte fica guardado. Vale para qualquer versão futura que mude um arquivo de decisão.

**Recuperação.** Queda em quatro pontos de cada operação: sempre inteira ou nenhuma. Em 140 passos sorteados com quedas, recusas do disco e cópias antigas, nenhuma operação se perdeu ou se repetiu depois de o disco voltar.

**Tamanho.** O código reunido tem 2.729.163 bytes. **A versão de transição, build 528, já foi publicada.** O código da P1.1 só chega a quem trocar o atualizador em Configurações. O empacotador recusa a ordem contrária.

## 10. Consumo de recursos

Uma hora simulada no Linux, com tudo ligado, contra o PR 46:

| | PR 46 | P1.1 |
|---|---:|---:|
| Tela, média por ciclo | 3,41 ms | 3,53 ms |
| Processador | 3,0 s | 3,1 s |
| Memória a mais | 1,1 MB | 1,0 MB |
| Disco | 237 KB | 237 KB |

- O diário ocupa cerca de 2,5 KB por operação. Ler 300 operações na abertura levou 0,3 s.
- As evidências de integridade têm no máximo 40 casos, e o programa não apaga nenhum.
- A prontidão só grava com uma janela aberta, uma vez por hora.
- O scanner corrigido guarda até cerca de 3.000 tokens na memória.
- Com as opções desligadas, nenhuma consulta a mais. Ligadas, elas cabem na mesma cota por minuto.

O uso por dias no Windows real, com antivírus, não foi medido.

## 11. Limitações e riscos

1. **Rede real.** Demora das fontes, frequência de 429 e chegada de compradores são suposições. Em cerca de 26 h de uso real não houve nenhum 429 do DEX Screener.
2. **O limite de 60 consultas por minuto é suposto** para as rotas de preço. A documentação não dá o número.
3. **As filas não ajudam** se o limite for do endereço de internet, se a fonte parar ou se repetir um preço antigo. Só uma segunda origem ajuda, e ela segue fora do motor.
4. **Pasta inteira restaurada de um backup antigo**, com o histórico junto, não é percebida. Todos os arquivos concordam entre si.
5. **O encadeamento do diário e das janelas mostra dano e engano, e não fraude.** Quem controla o computador pode refazer os hashes.
6. **Queda de energia** foi simulada em cada passo da gravação. Um corte físico não foi testado.
7. **Bloqueio desnecessário.** Uma diferença que o programa não explica para as entradas daquela carteira até alguém liberar. É o lado escolhido do erro.
8. **Primeira abertura depois de atualizar.** Se o histórico permanente tiver uma operação antiga que a carteira não tem, as entradas dela esperam a decisão da pessoa. Com os dados gravados pela 527, isso não aconteceu nos testes.
9. **Recusa curta a todos.** Com `filas_saida`, o intervalo médio sem cotação numa recusa de 30 s sem prazo piora de 43 s para 55 s. Em recusas de 120 s ou mais, melhora.
10. **Outro programa no mesmo endereço de internet** fica fora da conta das filas.
11. **Pausa do Honeypot.is** depois de falhas continua comum a todos os usos.
12. **Prontidão da amostra.** Pedir 500 contratos em 60 dias exige mais de oito compras diferentes por dia. No ritmo atual, uma janela pode terminar como insuficiente. O mesmo vale se menos de 90% das compras trouxerem o endereço do criador, o que ainda não foi medido.
13. **A cobertura do scanner** só chega à prontidão com a medição da P1 ligada. Sem ela, o critério fica insuficiente.
14. **Custos** seguem premissas publicadas. Nenhuma transação real foi medida.

## 12. Pendências para revisão independente

**Pontos que merecem mais atenção de quem revisar.** O que a revisão do Claude concluiu sobre cada um está na seção 14.

1. **A proteção sem opção** (`src/240`, `src/27`): se existe algum caso com a carteira íntegra em que ela muda uma decisão ou segura uma saída.
2. **A prova de equivalência** registrada em `src/40` para o hash novo. É ela que mantém a coorte.
3. **O caminho com a opção desligada** em `src/13`, `src/14` e `src/25`: se é de fato o de antes.
4. **A reserva das saídas** (`src/162`, `src/251`): se alguma ordem de chamadas passa de 60 por minuto ou deixa as saídas sem vaga.
5. **As vagas do scanner corrigido** (`src/182`): se o retorno dos recusados empurra pools novos para fora.
6. **A janela da prontidão** (`src/230`, `src/231`): se há outro jeito de escolher o período, trocar de carteira ou repetir a tentativa.
7. **Os testes que mudaram de propósito**, na seção 8.
8. **V07 contra V08**, na seção 6: a alternativa de perguntar a cada 60 s gastaria menos pedidos e resolveria o V08, mas mudaria o V07 e um teste da P1.

**Decisões que dependem do Kauan**

| Decisão | Efeito | Recomendação |
|---|---|---|
| Instalar a 528, já publicada, e trocar o atualizador em Configurações | Sem isso, nem a P1 nem a P1.1 chegam ao computador | Primeiro passo |
| Aceitar as duas rodadas em uma só publicação | O PR 47 contém o 46 | Sim, com tudo desligado e a mesma coorte |
| Ligar `filas_saida` | Coorte nova | Primeira a ligar, sozinha |
| Ligar `scanner_corrigido` | Outra coorte, e outros tokens | Depois, para não misturar os dois efeitos |
| Aprovar os limites marcados como proposta na [prontidão](REVISAO-P11-PRONTIDAO.md#2-critérios-versão-2) | Valem só para janelas registradas depois. Quatro são novos, do laboratório 45 | Antes da primeira janela |
| Registrar a primeira janela | Conta como a primeira tentativa, e não pode ser apagada | Só depois de escolher as opções, porque trocar de coorte no meio a torna insuficiente. Duração de 90 dias |
| Rever gas e taxa do motor | Muda saldo e decisões. Coorte nova | Esperar transações reais para conferir |
| Impedir carteiras de comprar juntas no mesmo pool | Muda decisões | Em US$ 5 o efeito é de 0,16 ponto. Pode esperar |
| Segunda origem de preço para as saídas | Muda vendas. É o que resolve fonte fora e 429 geral | Só depois de dados reais |

## 13. Como reverter

| Situação | O que fazer |
|---|---|
| Uma opção do motor com problema | Desligar em **Agente › Limites e custos**. Volta à coorte anterior |
| Carteira bloqueada | **Portfólio › Histórico › Integridade**. Os originais ficam em `evidencias-integridade/` |
| Versão com defeito | Fechar o programa e executar `Restaurar-versao.cmd`. Ver [RECOVERY](docs/memoria/RECOVERY.md) |
| Antes do merge | Fechar o PR 47. Nada chegou à `main`, e o PR 46 continua como estava |

## 14. Revisão do Claude

31/12/2026, a pedido do Kauan, porque o ChatGPT não estava disponível. Ponto de partida: `6cceae0`.

**Quanto ela é independente.** Não é a visão de outro modelo. As cinco frentes foram escritas por outras sessões do Claude, e a revisão as leu sem ter participado. Já a base, os contratos, as opções do motor (`src/250`), os testes conjuntos, a integração e este relatório foram feitos por quem revisou, assim como as correções abaixo. Essas partes merecem outra leitura quando possível. O PR 46 é revisado à parte.

### Defeitos achados e corrigidos

Cada um foi reproduzido antes, com um teste que falhava, e o mesmo teste passa depois.

| Defeito | Alcance | Teste |
|---|---|---|
| O disco recusava a linha de um bloqueio, e o bloqueio sumia ao reabrir, sem decisão da pessoa | Proteção das carteiras, sempre ativa. Exige um dano e uma recusa do disco juntos | `p1.1 revisao bloqueio` |
| Outro programa segurando o diário por um instante, na abertura, parava a simulação inteira até reabrir | Sempre ativa. É o que um antivírus pode fazer | `p1.1 revisao arquivo ocupado` |
| Um arquivo com duas posições iguais e sem identidade fazia toda gravação falhar e parava as saídas de todas as carteiras | Sempre ativa. Só com arquivo muito antigo ou danificado | `p1.1 revisao posicoes repetidas` |
| Relógio do computador atrasado em 3 h: as saídas ficavam sem perguntar o preço em 702 de 720 passadas, cerca de uma hora | Só com `filas_saida` ligada. **Correção parcial:** as saídas voltam a perguntar, mas a venda ainda espera (ver "O que fica aberto") | `p1.1 revisao filas` |
| A execução simulada nunca usava o preço das cotações: ouvia cada uma antes de o programa dizer se ela era nova. Zero de três ordens medidas | Só o estudo, que vem do PR 46. Sem a leitura da cadeia, a linha "preço na execução" ficava com o desvio fixo, e o critério de custos piores da prontidão também. Achado pela revisão do PR 46 | `p1 execucao no programa` |

Nenhum deles muda uma compra ou venda simulada em uso normal. Depois das correções, as 84.076 linhas de decisão continuam idênticas às da 527.

### Segunda passada, sobre as próprias correções

A pedido do Kauan, as cinco correções foram revisadas de novo. **A do bloqueio estava incompleta:** se só o diário fosse recusado até o programa fechar, a carteira era gravada sem ele e o bloqueio ainda sumia ao reabrir. Reproduzido com um teste que falhava. Agora a linha também vai para a pasta de emergência e volta na abertura seguinte. Se as duas pastas recusarem a gravação até o fim, o bloqueio ainda se perde.

Também foi procurado o defeito da execução simulada nos outros estudos que ouvem cotações. Nenhum outro resultado é afetado. O de carteiras também lê um campo cedo demais, mas pela leitura do código isso não muda o que ele conclui.

**Terceira passada, sobre a cópia de emergência.** A conversa que revisou os PRs 37 e 46 também leu este PR e achou o primeiro caso abaixo. Os outros três apareceram ao corrigi-lo. Todos foram reproduzidos com um teste que falhava, e exigem uma falha do disco antes.

| Defeito | Correção | Teste |
|---|---|---|
| Cópia de emergência em conflito com o diário bloqueava a carteira de novo em toda abertura, mesmo depois de a pessoa liberar | A cópia já julgada é renomeada e guardada | `p1.1 revisao copia de emergencia` |
| Com o diário recusado, a linha do bloqueio era gravada por cima dessa cópia. Veio da segunda passada | A cópia sai do lugar antes | O mesmo |
| Cópia ocupada por outro programa na abertura não era juntada, e a venda guardada nela não voltava | Novas tentativas, como no diário | `p1.1 revisao arquivo ocupado` |
| Cópia ocupada durante uma sessão inteira era apagada na seguinte se o diário já tivesse o mesmo número de operações. A venda sumia sem aviso | As operações são comparadas, e não só contadas. Se diferem, a carteira bloqueia e a cópia fica | O mesmo |

**Correção trazida do PR 57.** Depois de perder todos os registros, exportar para a pasta antiga apagava a última cópia das tabelas. A correção foi feita na conversa que revisou os PRs 37 e 46, e entrou aqui pelo commit `b596ad4`, junto com o número 528, que é daquela versão. A P1.1 precisa de outro número quando for autorizada.

### Os pontos da seção 12

| Ponto | Conclusão |
|---|---|
| 1. Proteção sem opção | Não segura nenhuma saída que possa ser gravada. Os três primeiros defeitos acima estavam aqui |
| 2. Prova de equivalência | Refeita para o hash novo |
| 3. Opções desligadas | O caminho é o de antes. As funções novas voltam sem agir |
| 4. Reserva das saídas | Em 60 sorteios de 10 minutos, nenhum minuto passou de 60 e nenhuma saída ficou sem vaga. **Exceção:** os estudos têm cota própria, e pela leitura do código, as consultas deles podem somar algumas além do limite se caírem no mesmo instante |
| 5. Vagas do scanner | Quem está nas páginas vem antes. Os recusados só ocupam lugar vazio |
| 6. Janela da prontidão | Não foi achado outro jeito de escolher o período. Trocar de carteira conta como nova tentativa |
| 7. Testes que mudaram | Nenhum foi enfraquecido. Faltavam dois na lista da seção 8, agora incluídos |
| 8. V07 contra V08 | Manter como está. É um estudo desligado |

### O que fica aberto

- **Relógio do computador atrasado.** Já existe na 527, com ou sem `filas_saida`. As cotações novas chegam com hora anterior à da última guardada e não a substituem até o relógio alcançar a hora antiga. A conversa que revisou os PRs 37 e 46 mediu, com o relógio 10 minutos atrás e uma queda de 50%: 485 s para vender sem nenhuma pausa por 429 e 640 s com uma pausa de 60 s. Com `filas_saida` ligada, 475 s e 480 s. A causa vem da leitura do código. Corrigir mexe no motor e depende de autorização.
- **Três falhas seguidas do disco.** Se a cópia de emergência ficar ocupada uma sessão inteira e o disco recusar o diário e a carteira de novo nessa sessão, a cópia nova substitui a antiga. Visto na leitura do código.
- **Rede real, antivírus e corte físico de energia** continuam sem teste.

### Parecer

**Aprovado para entrar na fila de publicação, com todas as opções desligadas, depois da build 528, já publicada**. O PR 46 já foi revisado e aprovado à parte, e o defeito achado nele está corrigido aqui. O parecer vale com a suíte do Windows verde no commit final. Isto não autoriza merge nem publicação, que dependem do Kauan. Ligar `filas_saida` ou `scanner_corrigido` é outra decisão, uma de cada vez.
