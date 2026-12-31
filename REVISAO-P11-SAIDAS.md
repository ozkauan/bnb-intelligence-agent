# Monitoramento das saídas

31/12/2026. Rodada P1.1, frente B. Correção pronta e **desligada de fábrica** (`filas_saida`, em Agente › Limites e custos). Nada foi publicado, integrado à `main` nem instalado. O laboratório 44 do Claude Duet foi conferido em C# e não mudou o código. Regras de compra, stops, alvos e a entrada de US$ 5 não mudaram.

## Resultado

1. **O defeito é real e tem correção.** Hoje, um HTTP 429 recebido pelo scanner cala também o monitor das posições. Com a opção ligada, só o scanner espera. Na simulação com espera de 300 s, a detecção de uma queda de 50% cai de 283 s para 41 s no p95.
2. **Desligada, nada muda.** As mesmas 84.076 linhas de decisão da build 527, com e sem os estudos.
3. **Ligada, o agente avalia posições em momentos em que hoje ficaria mudo.** Isso muda operações, então a coorte é outra. Cada diferença fica escrita em `motor_experimental`.
4. **Fila nenhuma resolve recusa a todos, fonte fora do ar nem preço congelado.** Nos dois primeiros, só uma segunda origem ajuda, como a leitura do pool na BNB Chain. Ela continua fora do motor e exige autorização.

Os tempos são de simulação. Nenhum 429 do DEX Screener apareceu em cerca de 26 h de uso real, então o ganho real depende de quantas vezes isso acontece.

## Defeitos e hipóteses

| Item | Conclusão | Causa e impacto | Correção | Teste | Limite |
|---|---|---|---|---|---|
| 429 do scanner cala as saídas | **Confirmado** | Uma pausa por servidor para o programa inteiro (`src/13`). As posições ficam sem preço por até 15 min | Pausa por uso: vale para quem a recebeu e para quem vem depois dele | `p1.1 saidas 429 do scanner` | Se o limite for do endereço de internet, as saídas também são recusadas |
| O mesmo ocorre com a GoPlus e com os nós da cadeia | **Confirmado** | O mesmo código | A mesma, sem contar consultas, porque não há número confirmado | `p1.1 saidas falhas juntas` | A pausa do Honeypot.is depois de falhas continua comum |
| O monitor espera até 12 s por uma resposta | **Confirmado** | A passada seguinte espera junto | 4 s e conexão própria. No uso real, 99% das respostas vieram em até 0,4 s | `p1.1 saidas indisponibilidade` | Só no DEX Screener |
| Outras partes podem gastar a cota das saídas | **Confirmado** em simulação com três redes | Não havia reserva | Reserva por uso, soma de no máximo 60 por minuto | `p1.1 saidas orcamento` e `p1 cotacoes filas` | O limite usado é suposto, ver abaixo |
| Resposta inválida gera venda falsa | **Refutado** | JSON cortado, sem preço, zero ou negativo são recusados | Nenhuma | `p1.1 saidas indisponibilidade` | |
| As filas descobrem um preço congelado | **Refutado** | A fonte confirma o preço antigo, e ele parece atual | Nenhuma. O tempo de detecção passou a contar da chegada do conteúdo, para o congelamento não parecer rapidez | `p1.1 saidas evidencias` | A leitura da cadeia, do modo como está no estudo, também não ajuda: só é chamada quando falta resposta |

## Como funciona

Ordem: saídas, ordens, scanner, estudos, outras redes.

| Uso | Reserva por minuto no DEX Screener | O que faz depois de um 429 |
|---|---:|---|
| Saídas | 24 com até 30 posições, 12 sem posição | Obedece ao prazo que recebeu. Sem prazo, espera 5, 10, 20 e 30 s. Como o monitor passa de 5 em 5 s, volta a perguntar em 10, 15, 25 e 35 s |
| Ordens em fila | 4 | Espera, junto com quem vem depois |
| Scanner | 20 | Igual |
| Estudos | 4 | Igual |
| Outras redes | 0, só a sobra | Igual |

- A soma nunca passa de 60 em qualquer janela de 60 s, inclusive para as saídas.
- Recusadas também, as saídas passam a obedecer ao maior prazo que o provedor já informou, mesmo que a outro uso. Depois da pausa, voltam primeiro e com uma consulta só.
- A [documentação do DEX Screener](https://docs.dexscreener.com/api/reference) diz 60 por minuto em algumas rotas e não dá número para as de preço. O menor valor foi usado em todas. O maior consumo medido no uso real foi de 36 por minuto.

## Medidas

1.000 simulações por linha, queda de 50% em 10 s. Segundos entre a queda e a detecção, p50 / p95 / p99.

| Falha | Hoje | Com as filas | Filas e BNB Chain (só estudo) |
|---|---:|---:|---:|
| Nenhuma | 26,5 / 41,4 / 44,8 | iguais | iguais |
| 429 ao scanner, espera de 60 s | 35,0 / 56,7 / 59,9 | **26,5 / 41,4 / 44,8** | iguais às filas |
| 429 ao scanner, espera de 300 s | 179,8 / 283,3 / 296,7 | **26,5 / 41,4 / 44,8** | iguais às filas |
| 429 ao scanner e 30% sem resposta | 185,0 / 287,6 / 302,9 | **27,7 / 44,3 / 50,8** | 12,0 / 32,1 / 39,1 |
| 429 ao scanner, 15% sem resposta e 15% inválidas | 182,8 / 287,3 / 299,5 | **28,1 / 45,2 / 51,7** | 17,0 / 37,4 / 44,6 |
| 30% sem resposta | 29,1 / 55,9 / 70,2 | 26,7 / 44,1 / 48,7 | 11,7 / 30,5 / 37,6 |
| 30% inválidas | 27,8 / 45,1 / 51,6 | iguais | 22,2 / 41,3 / 45,7 |
| Preço congelado por 120 s | 119,8 / 122,1 / 122,4 | iguais | iguais |
| Fonte fora por 120 s | 60,3 / 114,4 / 119,3 | 59,8 / 114,1 / 119,0 | 6,0 / 12,3 / 35,5 |
| 429 a todos, espera de 300 s | 180,1 / 285,2 / 296,7 | 180,3 / 285,5 / 296,8 | 5,9 / 10,5 / 10,9 |
| Fonte e BNB Chain fora por 120 s | 60,3 / 114,4 / 119,3 | 59,8 / 114,1 / 119,0 | 59,2 / 113,5 / 118,3 |

Idade das cotações, em segundos, p50 / p95 / p99:

| Falha | Sem ouvir a fonte, hoje | Com as filas | Idade do preço, hoje | Com as filas |
|---|---:|---:|---:|---:|
| Nenhuma | 2,5 / 4,8 / 5,0 | iguais | 26,5 / 41,6 / 45,1 | iguais |
| 429 ao scanner, espera de 300 s | 110,5 / 272,5 / 291,4 | 2,5 / 4,8 / 5,0 | 135,9 / 298,6 / 320,9 | 26,6 / 41,6 / 45,2 |
| 30% sem resposta | 6,3 / 29,7 / 44,3 | 3,5 / 13,0 / 18,9 | 28,5 / 54,8 / 71,2 | 27,4 / 44,5 / 51,1 |
| Preço congelado por 120 s | 2,5 / 4,8 / 5,0 | iguais | 30,7 / 124,2 / 146,2 | iguais |

Nenhuma venda falsa em nenhuma linha. Os cerca de 26 s sem falha vêm da própria fonte, que repete cada resposta por até 30 s. Tabela completa: `Testes.exe --cotacoes <pasta> 1000`.

## Diferenças com a opção ligada

`p1.1 saidas diferencas` roda cada situação duas vezes, desligada e ligada.

| Situação | Hoje | Com as filas |
|---|---|---|
| Sem falhas, fonte fora, respostas inválidas, preço repetido, 429 às próprias saídas com prazo, 429 só nas listas | | As mesmas operações e nenhuma linha de diferença |
| 429 ao scanner sem movimento de preço | Mudo | Pergunta. As mesmas operações |
| Queda que continua durante a pausa | Vende depois, a 0,20 | Vende na passada seguinte, a 0,70 |
| Queda que volta durante a pausa | Não vende | **Vende a 0,50**, porque viu a queda |
| Alta durante a pausa | Não realiza | Realiza metade no alvo |
| Ordem em fila durante a pausa | Expira | É preenchida, se todas as regras ainda aprovarem |
| 429 às próprias saídas, sem prazo | Volta em 10, 20, 40, 80 e 120 s | Volta em 5, 10, 20 e 30 s, na passada seguinte do monitor |
| Resposta que demora mais de 4 s | Espera até 12 s | Desiste e pergunta de novo |
| Cota do minuto esgotada | Pergunta | Quem vem depois espera |

A quarta linha mostra que ver mais nem sempre rende mais. Se a opção melhora o resultado, só uma coorte própria responde.

## Laboratório 44 do Duet, a parte das saídas

O laboratório traduziu o código do PR 40 para JavaScript. Aqui os mesmos casos rodaram com as classes do programa (`p1.1 saidas laboratorio 44`). Os 17 vetores são da frente do scanner.

### O que ele mediu no código

| Medida | Laboratório | C#, opção desligada | C#, opção ligada | Conclusão |
|---|---:|---:|---:|---|
| Silêncio da fila do estudo depois de um único 429 sem prazo | 610 s | 610 s | 610 s | **Confirmado** |
| Pausa do agente no mesmo caso | 10 s | 10 s, saídas incluídas | Scanner 30 s. Saídas 0 s, ou 5 s se a recusa foi delas | **Confirmado** hoje, **já corrigido** para as saídas com a opção |
| Cota suposta e reserva das posições | 60 e 24 por minuto | 60 e 24 | 60 e 24 | **Confirmado** |

Os 610 s são 10 s de pausa e 10 minutos de cautela de `src/84`. Eles calam a fila do scanner candidato e o estudo de rejeições, não as saídas. São de propósito, para o estudo não disputar a fonte com as posições. Foram mantidos: o custo é cobertura do candidato, assunto da frente do scanner.

### Posições abertas

Três corridas de 2 horas, três posições lidas a cada 5 s. Parte das leituras com resposta, número de 429 e maior intervalo sem cotação.

| Limite da fonte e outros usos | Scanner | Laboratório | C#, desligada | C#, ligada |
|---|---|---:|---:|---:|
| 300 ou 60 por minuto, até 30 outros | Todos | 100%, 0, 5 s | igual | igual |
| 60 por minuto, 36 outros | Nenhum | 100%, 0, 5 s | igual | igual |
| 60 por minuto, 36 outros | Atual | 97,7%, 50, 15 s | 96,6%, 73, 15 s | **100%, 0, 5 s** |
| 60 por minuto, 36 outros | Atual e fila | 97,4%, 69, 15 s | 96,4%, 84, 15 s | **100%, 0, 5 s** |
| Recusa de 60 s a todos | Atual | 98,9%, 15, 85 s | igual | 98,8%, 22, 90 s |

- **No limite da fonte: confirmado, e a opção corrige.** As recusas foram todas do scanner e dos outros usos, e as saídas pagaram com a pausa comum. A contagem não é idêntica porque os segundos em que cada ciclo cai não são os mesmos.
- **O preço é dos outros usos.** Com as filas, eles recebem de 31% a 89% do que pediram, conforme a fila em que estão, e o scanner chega a cair para 41% quando disputa a própria fila. O maior uso real medido foi 36 por minuto ao todo, longe disso.
- **Recusa a todos: confirmado, e a opção não resolve.** O laboratório não contradiz a tabela de detecção acima: ela também não mostra ganho nesse caso.

### O que a conferência acrescentou

| Caso, fora do laboratório | Desligada | Ligada |
|---|---:|---:|
| Recusa a todos por 30 s, sem prazo, intervalo médio sem cotação | 43 s | **55 s, pior** |
| A mesma, por 60 s | 87 s | 90 s |
| A mesma, por 120 s | 172 s | 125 s |
| A mesma, por 300 s | 418 s | 335 s |
| Outro programa no mesmo endereço, 36 por minuto, limite de 60 | 96,6% | 100% |
| Outro programa, 50 por minuto | 30,4% | 72,1% |
| Outro programa, 60 por minuto | 2,0% | **0,6%, pior** |

- **Recusa curta: a opção volta um pouco depois.** A espera de 5 s conta da chegada da recusa e perde a passada seguinte por fração de segundo. Descontar 1 s levou os 30 s a 40 s e os 300 s a 310 s, mas quase dobrou as recusas com a fonte cheia por outro programa (de 613 para 1.111) e baixou as respostas de 72% para 62%. **Não foi adotado:** não há 429 real para dizer qual caso acontece, e insistir mais vai contra o limite do provedor.
- **As filas só contam o que passa pelo programa.** Se outro programa usa quase todo o limite do endereço, só uma segunda origem ajuda.

Tabelas: `posicoes-abertas.csv` e `recusa-a-todos.csv`, geradas por `Testes.exe --cotacoes <pasta>`. Tudo é simulado: o limite real da rota de preços não foi medido, nem pelo laboratório nem aqui.

## Evidências para a prontidão

- `saida_preco_em_dia`: segundos com posição aberta e cotação utilizável em até 15 s. Programa parado conta como falta.
- `saida_queda_detectada`: uma por queda vendida, boa quando a venda veio em até 60 s depois da chegada da última cotação acima do stop. A idade do preço dentro da fonte é desconhecida e não entra na conta.
- O programa mede p50, p95 e p99 enquanto roda, em Diagnósticos e em `saidas/tempos.csv`. Não faz consultas.
- Uma queda que nenhuma fonte mostrou não aparece no segundo critério. Ela só pode aparecer no primeiro.

## Provas

- `--decisoes` e `--decisoes-estudos`, desligada: idênticas à 527. `--decisoes-motor` com `filas_saida`: só muda a linha da chave.
- 178 verificações novas nos nove grupos `p1.1 saidas`. Resultado do Windows no PR.
- Código novo: `src/251` (decisão) e `src/164` (estudo), com a segunda versão de `src/162`. Fora da lista da frente, só uma chamada em `src/84-CotaExperimental.cs`, para contar as consultas do estudo de rejeições.

## O que falta

- **Voltar para a versão de transição (PR 37) vindo da 526:** ela não conhece um código de decisão feito depois dela, e abre a própria coorte. Vale para qualquer frente da P1.1 que mude um arquivo de decisão. Saldo, posições, histórico e o tempo da primeira coorte continuam guardados.
- Nada disto rodou com a rede real. O próximo passo seria uma coorte com a opção ligada, em Paper Mode, se o Kauan autorizar uma versão.
