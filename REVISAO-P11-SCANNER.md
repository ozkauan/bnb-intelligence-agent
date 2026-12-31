# Scanner corrigido

Frente C da rodada P1.1, 30/12/2026. **Em revisão**: sem merge, publicação ou instalação. A opção `scanner_corrigido` vem **desligada de fábrica** e, ligada, abre outra coorte. Nenhum filtro de mercado ou de segurança, stop, alvo, limite, perfil ou valor de entrada mudou.

O repositório é público. Dos registros reais só aparecem contagens, sem sessão, hora, token ou operação.

## 1. Conclusão

- **A página de pools novos passa a ser baixada a cada 120 s**, em vez de 180 a 240 s, com o mesmo número de pedidos.
- **Em mercados simulados, a primeira cotação vem antes.** A mediana cai de cerca de 120 s para 77 s, e o p95 de cerca de 228 s para 134 s. O corrigido também mostra pools que o atual nunca viu. Em um cenário com pools demais, perde alguns que o atual vê (seção 3).
- **O julgamento não mudou.** Em 3.816 avaliações do mesmo token no mesmo instante, os três perfis responderam igual nas duas versões. Cada token a mais tem o motivo gravado.
- **Desligado, o motor é o da 527:** 84.076 linhas iguais em `--decisoes` e em `--decisoes-estudos`.
- **Nada disso rodou na rede real.** Ver um token antes não quer dizer que ele seja uma boa entrada.

### Material do Duet que falta

O laboratório 44 não está no projeto. **Os 17 vetores e os oito casos falhos não foram reproduzidos**, e nenhum foi suposto. Preciso de:

1. Os 17 vetores, com a entrada e o resultado esperado de cada um.
2. A lista dos oito casos falhos, com o resultado que o Duet obteve.
3. O código ou a descrição do scanner que o Duet usou para rodá-los.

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
| Normal, 170 pools por hora | 2.181 | 120 e 228 | 77 e 134 | 0 | 360 |
| Calmo, 60 por hora | 799 | 114 e 229 | 75 e 134 | 0 | 45 |
| Cheio, 480 por hora | 6.162 | 97 e 184 | 80 e 133 | **51** | 1.499 |
| A fonte lista o pool em 120 s | 2.181 | 162 e 228 | 135 e 191 | 0 | 359 |
| 10% das páginas falham | 2.181 | 128 e 261 | 76 e 136 | 0 | 396 |
| 10% dos pedidos falham | 2.181 | 124 e 229 | 79 e 136 | 0 | 360 |
| Moeda na frente e token repetido | 2.189 | 123 e 235 | 79 e 135 | 0 | 646 |

A mediana e o p95 são os do mercado do meio, entre os cinco. A página de pools novos veio a cada 210 s hoje e a cada 120 s no corrigido, em todos os cenários.

**No cenário cheio, o corrigido perde 51 pools que o atual viu**, e três deles passariam no filtro de mercado. As duas páginas são baixadas em horas diferentes, e com tantos pools nascendo cada uma perde os seus. O saldo é a favor do corrigido, mas a perda existe.

Pedidos à GeckoTerminal, na soma dos cinco mercados: de 510 para 490 no cenário normal, e nunca acima do atual.

O DEX Screener recebeu o mesmo número de pedidos em todos os cenários sem falha de página. Quando a página falha, o atual pede menos só porque esqueceu tokens. O corrigido fica sempre em até 5 pedidos por ciclo de 30 s, dentro da cota combinada com a frente das saídas.

**O que passa no filtro de mercado também aumenta, mas esse número depende do mercado inventado.** Na simulação, os compradores aparecem até 45 minutos depois da criação, e o atual já esqueceu o token. O ganho real não pode ser lido dali.

## 4. Com a opção ligada, o que muda

`motor_experimental.csv` recebe uma linha cada vez que o corrigido pede ou deixa de pedir algo diferente do atual. Em um mercado de uma hora, com 5% dos pedidos falhando:

| Motivo gravado | Linhas |
|---|---:|
| Pedido sem resposta: o token fica, sem cotação válida | 179 |
| Página renovada antes | 108 |
| Recusa que pode passar | 91 |
| Moeda na frente do par | 28 |
| Sem vaga no pedido: esperou a vez | 25 |
| Sem liquidez até agora | 17 |

- **Só no corrigido:** 1.111 avaliações, todas com motivo gravado.
- **Só no atual:** 37 avaliações. Sete têm motivo. Nas outras 30, a página do atual foi baixada um pouco antes, e o corrigido passou a pedir o token em até uma página (120 s). **Ele não consegue anotar um token que ainda não viu**, então essa diferença não aparece no arquivo.
- A referência do arquivo é uma imitação do ritmo do scanner atual. Os dois não rodam juntos na rede real, porque isso dobraria os pedidos.

`--decisoes-motor` com a opção ligada muda só a linha `CHAVE`, que é a da coorte.

## 5. Provas

- Dez grupos `p1.1 scanner`: relógio, fila, recusas, limite final, mesma janela, falhas, janela, mesmas regras e evidências de prontidão.
- Falhas testadas: página fora por 20 minutos, vazia, quebrada ou que não é uma página, limite da fonte, 10% das páginas e 10% dos pedidos sem resposta, e relógio que volta.
- Consumo: 20.160 ciclos, uma semana de uso, levam cerca de 7 s de processamento no total. A memória para em cerca de 3.000 tokens.
- Suíte completa no Linux, em quatro partes: cerca de 353 mil verificações. Uma falha apareceu, porque o relatório novo surgia na tela mesmo desligado. Foi corrigida, e o grupo passou. O resultado do Windows fica no pull request.
- Prontidão: `scanner_cobertura` e `scanner_em_dia` são publicadas uma vez por pool. Dependem da medição do scanner da P1, também desligada. Sem ela, o critério fica insuficiente, e não zero.
- `Testes.exe --scanner-comparacao saida.csv [mercados]` refaz a tabela da seção 3.

## 6. Limites

- **Simulação não é a rede.** Quanto a fonte demora para listar um pool, quantos nascem por hora e quando os compradores chegam são suposições.
- Mais tokens vistos significam mais auditorias e candles, dentro dos limites por ciclo que já existem. O efeito na espera das auditorias não foi medido.
- O plano não é gravado. Ao reabrir o programa, a memória dos esquecidos começa do zero.
- Uma rajada de mais de 20 pools em 120 s ainda perde pools.
- Para saber se ajuda, é preciso ligar a opção e comparar coortes. Isso depende da autorização do Kauan.
