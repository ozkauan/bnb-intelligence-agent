# Scanner corrigido

Frente C da rodada P1.1, 30/12/2026. **Em revisão**: sem merge, publicação ou instalação. A opção `scanner_corrigido` vem **desligada de fábrica** e, ligada, abre outra coorte. Nenhum filtro de mercado ou de segurança, stop, alvo, limite, perfil ou valor de entrada mudou.

O repositório é público. Dos registros reais só aparecem contagens, sem sessão, hora, token ou operação.

## 1. Conclusão

- **A página de pools novos passa a ser baixada a cada 120 s**, em vez de 180 a 240 s, com o mesmo número de pedidos.
- **Em mercados simulados, a primeira cotação vem antes.** A mediana cai de cerca de 120 s para 77 s, e o p95 de cerca de 228 s para 134 s. O corrigido também mostra pools que o atual nunca viu. Em um cenário com pools demais, perde alguns que o atual vê (seção 3).
- **O julgamento não mudou.** Em 3.816 avaliações do mesmo token no mesmo instante, os três perfis responderam igual nas duas versões. Cada token a mais tem o motivo gravado.
- **Desligado, o motor é o da 527:** 84.076 linhas iguais em `--decisoes` e em `--decisoes-estudos`.
- **Nada disso rodou na rede real.** Ver um token antes não quer dizer que ele seja uma boa entrada.

### Laboratório 44 do Duet

Os 17 vetores chegaram em 30/12/2026 e rodaram no C# de verdade. **Os oito casos falhos se confirmaram, e os outros nove passam**, como o Duet relatou. Sete foram corrigidos. O oitavo, V08, foi corrigido em parte, porque a letra dele contradiz o V07. Três dos defeitos também existiam no scanner corrigido deste PR, e saíram dele. Detalhes na seção 5.

## 2. Defeitos e hipóteses

| # | Hipótese | Estado | Evidência | Correção |
|---|---|---|---|---|
| S1 | A página demora 180 a 240 s porque a resposta da memória reinicia a espera | **Confirmada** na P1 | Teste `p1 descoberta renovacao do scanner atual` | A espera só recomeça com uma página baixada de verdade |
| S2 | Quando um pedido de 30 tokens falha, eles somem do radar e perdem a auditoria | **Confirmada** no código da janela | `p1.1 scanner janela`: hoje o token some | Ficam no radar **sem cotação válida**, então não podem ser comprados, e são os primeiros do ciclo seguinte |
| S3 | Quando uma das duas páginas falha, o que ela tinha trazido antes é jogado fora, e só a outra fica | **Confirmada** no código | `p1.1 scanner falhas` | Cada página tem o seu relógio, e a anterior continua valendo |
| S4 | Quem sai da página antes de ter liquidez, ou foi recusado por motivo passageiro, é esquecido | **Confirmada** | P1: só 579 de 1.601 (36%) voltaram ao radar | Volta por até uma hora, cada vez menos, só em vagas que o pedido já deixava vazias |
| S5 | O corte de 30 linhas sem liquidez esconde tokens recém-pedidos | **Inconclusiva** | Na 521, esse limite enche em 25% a 60% dos ciclos, conforme a sessão. 126 tokens só foram pedidos em ciclos assim e nunca tiveram cotação. Não se sabe se a fonte tinha preço | O recém-pedido vem antes do que só a busca trouxe. Os limites são os mesmos |
| S6 | O corte de 75 pools esconde candidatos | **Refutada** nos registros vistos | O máximo foi 44 | Nenhuma |
| S7 | Um token repetido em vários pools, páginas ou listas gasta vagas | **Confirmada** em teste | `p1.1 scanner fila` | Um endereço, um caso. Nome e símbolo nunca são a identidade |
| S8 | Quando a página traz o WBNB na frente, o token do par é perdido | Confirmada no código, **nunca vista** nos registros | `p1.1 scanner mesmas regras` | O token passa a ser o outro lado do par |
| S9 | A página de tendência merece o mesmo ritmo da de pools novos | **Refutada**, em análise exploratória | Dos tokens que passaram no filtro de mercado, cerca de 1,4% vieram dela | Uma vez a cada 30 minutos. Os pedidos poupados pagam a página de pools novos |
| S10 | Mais de 20 pools novos entre duas páginas se perdem | **Confirmada** só na simulação | Seção 3, cenário cheio | Menor com 120 s, e não eliminada |

S5, S6 e S9 usam a mesma amostra da 521 que orientou o desenho. Servem para explicar a escolha, e não para validá-la.

### Correção de um número da P1

A P1 atribuiu 79 recusas (HTTP 429) da GeckoTerminal ao limite de 6 pedidos por minuto do motor. **Isso está errado.** 78 delas vieram de uma sessão de uma build antiga, sem o limitador, que chegou a 7 a 10 por minuto. Com o limitador atual houve **uma recusa em cerca de 1.630 pedidos**. Por isso o limite continua em 6, e `src/12` não foi alterado.

## 3. Comparação

O código dos dois scanners, por HTTP, contra o mesmo mercado inventado: mesmos pools, mesmos atrasos, mesmas falhas nos mesmos instantes e mesmos ciclos. São cinco mercados de três horas por cenário. Os tempos são da criação até a primeira cotação, em segundos, nos pools que os dois viram.

| Cenário | Pools | Hoje, mediana e p95 | Corrigido, mediana e p95 | Só o atual viu | Só o corrigido viu |
|---|---:|---:|---:|---:|---:|
| Normal, 170 pools por hora | 2.181 | 123 e 228 | 77 e 134 | 0 | 367 |
| Calmo, 60 por hora | 799 | 114 e 229 | 75 e 134 | 0 | 47 |
| Cheio, 480 por hora | 6.162 | 97 e 182 | 79 e 133 | **48** | 1.491 |
| A fonte lista o pool em 120 s | 2.181 | 162 e 228 | 135 e 191 | 0 | 366 |
| 10% das páginas falham | 2.181 | 128 e 261 | 76 e 136 | 0 | 398 |
| 10% dos pedidos falham | 2.181 | 123 e 229 | 79 e 136 | 0 | 367 |
| Moeda na frente e token repetido | 2.189 | 123 e 235 | 79 e 135 | 0 | 648 |

A mediana e o p95 são os do mercado do meio, entre os cinco. A página de pools novos veio a cada 210 s hoje e a cada 120 s no corrigido, em todos os cenários.

**No cenário cheio, o corrigido perde 48 pools que o atual viu**, e três deles passariam no filtro de mercado. As duas páginas são baixadas em horas diferentes, e com tantos pools nascendo cada uma perde os seus. O saldo é a favor do corrigido, mas a perda existe.

Pedidos à GeckoTerminal, na soma dos cinco mercados: de 510 para 490 no cenário normal, e nunca acima do atual.

O DEX Screener recebeu o mesmo número de pedidos em todos os cenários sem falha de página. Quando a página falha, o atual pede menos só porque esqueceu tokens. O corrigido fica sempre em até 5 pedidos por ciclo de 30 s, dentro da cota combinada com a frente das saídas.

**O que passa no filtro de mercado também aumenta, mas esse número depende do mercado inventado.** Na simulação, os compradores aparecem até 45 minutos depois da criação, e o atual já esqueceu o token. O ganho real não pode ser lido dali.

## 4. Com a opção ligada, o que muda

`motor_experimental.csv` recebe uma linha cada vez que o corrigido pede ou deixa de pedir algo diferente do atual. Em um mercado de uma hora, com 5% dos pedidos falhando:

| Motivo gravado | Linhas |
|---|---:|
| Pedido sem resposta: o token fica, sem cotação válida | 179 |
| Página renovada antes | 108 |
| Recusa que pode passar | 92 |
| Moeda na frente do par | 28 |
| Sem vaga no pedido: esperou a vez | 24 |
| Sem liquidez até agora | 17 |

- **Só no corrigido:** 1.113 avaliações, todas com motivo gravado.
- **Só no atual:** 37 avaliações. Sete têm motivo. Nas outras 30, a página do atual foi baixada um pouco antes, e o corrigido passou a pedir o token em até uma página (120 s). **Ele não consegue anotar um token que ainda não viu**, então essa diferença não aparece no arquivo.
- A referência do arquivo é uma imitação do ritmo do scanner atual. Os dois não rodam juntos na rede real, porque isso dobraria os pedidos.

`--decisoes-motor` com a opção ligada muda só a linha `CHAVE`, que é a da coorte.

## 5. Os 17 vetores do Duet

O laboratório testa a **fila experimental da P1** (`src/180`), um estudo desligado que nunca entrega nada ao motor. O Duet rodou uma tradução para JavaScript. Aqui os vetores rodaram no C# do projeto, primeiro sem mudar nada e depois com a correção.

| Vetor | Esperado pelo Duet | C# antes | C# depois | Decisão |
|---|---|---|---|---|
| V01, 20 pools em um pedido | 0:20 | igual | igual | |
| V02, 21 pools em um pedido | 0:21 | igual | igual | |
| V03, 31 pools | 0:30 20:1 | igual | igual | |
| V04, pico de 100 | 30 30 30 10 | igual | igual | |
| V05, evento repetido | 1 caso, 1 repetido | igual | igual | |
| V06, segundo pool antes da cotação | 0 s | igual | igual | |
| V07, perguntas espaçadas | 0, 45, 117, 233, 418 e 713 s | igual | igual | |
| **V08**, listado aos 300 s, cotado em até 60 s | sim | não, 160 s | sim com outros pools na fila; sozinho, 160 s | Corrigido em parte |
| V09, recusa da fonte | 60 s | igual | igual | |
| **V10**, recusa não alonga a espera | 60, 105 e 177 s | 60 e 132 s | igual ao esperado | Corrigido |
| **V11**, volta depois de encerrar sem cotação | sim | não | sim | Corrigido |
| **V12**, volta depois de perder a liquidez | sim | não | sim | Corrigido |
| **V13**, migração com o caso aberto | sim | não | sim | Corrigido |
| **V14**, estudo cheio | sim | não | sim | Corrigido |
| V15, recusa passageira do motor | 90 s | igual | igual | |
| **V16**, relido antes de 5 min | sim | não | sim | Corrigido |
| **V17**, a fila chegou depois | sem cotação própria | 0 s, como empate | igual ao esperado | Corrigido |

### Causa e correção de cada um

- **V08.** A espera entre perguntas crescia até 10 minutos. **V07 e V08 não cabem juntos:** até os 300 s as duas filas são idênticas, e um proíbe a pergunta que o outro exige. A regra do V07 ficou. O pool que espera passa a ocupar as vagas vazias dos pedidos que já iriam sair. Na simulação da fila com 60 pools por hora, o tempo entre a fonte listar e a cotação cai de 50 s para 28 s na mediana e de 264 s para 59 s no p95. Só um pool sozinho no estudo inteiro ainda espera.
- **V10.** Um pedido recusado contava como pergunta feita. Não conta mais.
- **V11 e V12.** O caso encerrado prendia o token por 48 horas. Um pool que nasceu depois agora abre um caso novo, e o antigo fica como terminou. Quem foi acompanhado vivo até o fim não volta, porque não é descoberta.
- **V13.** O caso ficava preso ao primeiro pool. Quando ele perde a liquidez, o pool novo segue em um caso próprio, com a hora em que cada lado o viu. A perda do primeiro continua contada.
- **V14.** O pool sem vaga era só contado. Agora espera até uma hora, e o mais novo entra primeiro. O limite de 1.000 casos é o mesmo.
- **V16.** Só o motor marcava releitura. O que apenas a fila vê e fica fora do filtro é relido aos 3 minutos, no máximo cinco vezes. O filtro é o mesmo.
- **V17.** A comparação usava a primeira cotação dos dois lados, e por isso nunca mostrava a fila atrás. O relatório ganhou a fila sozinha: antes, depois e quando ela não perguntou.

**Custo.** O limite continua em 3 pedidos por minuto. Dentro dele, a releitura do V16 usa mais: com 60 pools por hora fora do filtro, de 2,52 para 2,65 por minuto. Com 480 por hora, a releitura disputa vagas, e o p95 fica em 239 s, contra 269 s antes.

**Alternativa medida, não adotada.** Perguntar a cada 60 s nos primeiros 15 minutos resolveria o V08 sozinho e, por juntar os pools no mesmo pedido, gastaria menos: 0,98 pedido por minuto com 60 pools por hora. Em troca, o V07 e um teste da P1 teriam de mudar. É uma escolha para a revisão.

### Perdas sem vetor

- **Pool fora das fábricas V2 e V3: recusado de propósito.** A fila lê só as duas fábricas da PancakeSwap, e outro endereço exigiria conferência na rede real. Se o pool aparecer na página do scanner, ele entra no estudo e é perguntado, agora com teste.
- **Par com moeda desconhecida: recusado de propósito.** Sem saber qual lado é o dinheiro, escolher um seria adivinhar. O evento é contado. O pool também entra se a página o mostrar.

### O mesmo defeito no scanner corrigido

É o que o motor usaria com a opção ligada, então cada situação foi repetida em `src/182` (`p1.1 scanner vetores no corrigido`).

| Situação | Antes | Agora |
|---|---|---|
| V08: fora da página, listado aos 300 s | **Defeito:** 540 s de espera, porque as perguntas feitas na página alongavam a seguinte | 0 s no caso do Duet. Quem for listado logo depois espera até 90 s |
| V10: pedido perdido | **Defeito:** alongava a espera | Não alonga |
| V11: token que volta à página depois de mais de uma hora | **Defeito:** era esquecido ao sair dela de novo | Tem outra hora inteira |
| V12 e V13: liquidez que muda de pool | Sem defeito: o pedido é por token, e vale o pool com liquidez | Teste novo |
| V14: memória cheia | Sem defeito: sai o mais antigo | Teste novo |
| V16: recusado pelo filtro | Sem defeito: relido a cada ciclo enquanto está na página e por mais 4 minutos | Teste novo |
| V17 | Não se aplica: é uma conta do relatório da fila | |

São vagas que já existiam, então nenhum pedido a mais. O defeito do contrato continua definitivo, mesmo quando o token volta.

### O que não aceitei do laboratório

- **Os percentuais de cobertura** (por exemplo, 99,9% contra 74% aos 60 minutos) usam atrasos da Solana e da Ethereum. Não valem como medida da BNB Chain, e o próprio Duet diz isso.
- **O silêncio de cerca de 10 minutos depois de um 429 do motor** está certo, e fica. O estudo cede a fonte ao motor e às posições.

## 6. Provas

- Doze grupos `p1.1 scanner`: relógio, fila, recusas, limite final, mesma janela, falhas, janela, mesmas regras, evidências de prontidão, vetores do Duet, vetores no corrigido e fila sozinha.
- Falhas testadas: página fora por 20 minutos, vazia, quebrada ou que não é uma página, limite da fonte, 10% das páginas e 10% dos pedidos sem resposta, e relógio que volta.
- Consumo: 20.160 ciclos, uma semana de uso, levam cerca de 7 s de processamento no total. A memória para em cerca de 3.000 tokens.
- Suíte completa no Linux, em quatro partes, com as correções do laboratório 44: 354.859 verificações, nenhuma falha. O resultado do Windows fica no pull request.
- Prontidão: `scanner_cobertura` e `scanner_em_dia` são publicadas uma vez por pool. Dependem da medição do scanner da P1, também desligada. Sem ela, o critério fica insuficiente, e não zero.
- `Testes.exe --scanner-comparacao saida.csv [mercados]` refaz a tabela da seção 3. Ela foi refeita depois das correções do laboratório 44. De uma execução para outra, os números variam um pouco, até no scanner atual, que não mudou (mediana de 120 e de 123 s no cenário normal).

## 7. Limites

- **Simulação não é a rede.** Quanto a fonte demora para listar um pool, quantos nascem por hora e quando os compradores chegam são suposições.
- Mais tokens vistos significam mais auditorias e candles, dentro dos limites por ciclo que já existem. O efeito na espera das auditorias não foi medido.
- O plano não é gravado. Ao reabrir o programa, a memória dos esquecidos começa do zero.
- Uma rajada de mais de 20 pools em 120 s ainda perde pools.
- Para saber se ajuda, é preciso ligar a opção e comparar coortes. Isso depende da autorização do Kauan.
