# Monitoramento das saídas

30/12/2026. Rodada P1.1, frente B. Correção pronta e **desligada de fábrica** (`filas_saida`, em Agente › Limites e custos). Nada foi publicado, integrado à `main` nem instalado. Regras de compra, stops, alvos e a entrada de US$ 5 não mudaram.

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
| Saídas | 24 com até 30 posições, 12 sem posição | Obedece ao prazo que recebeu. Sem prazo, volta em 5, 10, 20 e 30 s |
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
| 429 às próprias saídas, sem prazo | Volta em 10, 20, 40, 80 e 120 s | Volta em 5, 10, 20 e 30 s |
| Resposta que demora mais de 4 s | Espera até 12 s | Desiste e pergunta de novo |
| Cota do minuto esgotada | Pergunta | Quem vem depois espera |

A quarta linha mostra que ver mais nem sempre rende mais. Se a opção melhora o resultado, só uma coorte própria responde.

## Evidências para a prontidão

- `saida_preco_em_dia`: segundos com posição aberta e cotação utilizável em até 15 s. Programa parado conta como falta.
- `saida_queda_detectada`: uma por queda vendida, boa quando a venda veio em até 60 s depois da chegada da última cotação acima do stop. A idade do preço dentro da fonte é desconhecida e não entra na conta.
- O programa mede p50, p95 e p99 enquanto roda, em Diagnósticos e em `saidas/tempos.csv`. Não faz consultas.
- Uma queda que nenhuma fonte mostrou não aparece no segundo critério. Ela só pode aparecer no primeiro.

## Provas

- `--decisoes` e `--decisoes-estudos`, desligada: idênticas à 527. `--decisoes-motor` com `filas_saida`: só muda a linha da chave.
- 150 verificações novas nos oito grupos `p1.1 saidas`. Resultado do Windows no PR.
- Código novo: `src/251` (decisão) e `src/164` (estudo), com a segunda versão de `src/162`. Fora da lista da frente, só uma chamada em `src/84-CotaExperimental.cs`, para contar as consultas do estudo de rejeições.

## O que falta

- **Voltar para a versão de transição (PR 37) vindo da 526:** ela não conhece um código de decisão feito depois dela, e abre a própria coorte. Vale para qualquer frente da P1.1 que mude um arquivo de decisão. Saldo, posições, histórico e o tempo da primeira coorte continuam guardados.
- **Laboratórios 43 a 47 do Claude Duet:** não estão no projeto. Faltam os arquivos ou pacotes de cada um, com os casos usados. Nenhum resultado deles foi suposto aqui.
- Nada disto rodou com a rede real. O próximo passo seria uma coorte com a opção ligada, em Paper Mode, se o Kauan autorizar uma versão.
