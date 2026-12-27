# As duas operações da validação da 521, comparadas com a 524

27/12/2026. Somente simulação. Sessão `20261227-032143-9ab32790`, build 521, trecho validado de 03:22:28 a 12:22 UTC (8 h 59 min). Horários em UTC; em Brasília são três horas a menos.

**Resultado:** a 521 fez uma operação com ganho de US$ 1,5344 e outra com perda de US$ 1,0178. Com os mesmos dados, **a 524 não faria nenhuma das duas compras** nos momentos em que a 521 comprou. Nos dois casos, a cotação seguinte mostrava queda de quase 5% em 5 minutos, e a 521 comprou sem esperar por ela.

Isso não prova que a 524 dá mais ou menos lucro. São dois casos: ela evitaria a perda e também abriria mão do ganho.

## Como a reconstrução foi feita

- O código real da 521 e o da 524 rodaram com um relógio simulado, recebendo as cotações do diagnóstico na ordem e na hora em que chegaram.
- O código da 521 repetiu as duas operações com o mesmo resultado, até a última casa gravada. Isso mostra que a reconstrução é fiel.
- Nenhuma cotação do Shadow foi usada para comprar ou vender, e nenhum preço foi inventado. Onde o registro acaba, a resposta é "dados insuficientes".
- A 521 só acompanha um pool a cada 5 segundos enquanto ele está em observação, na fila ou em carteira. Depois da venda histórica restam as leituras do scanner, a cada 30 segundos.

| Cenário | GMC | 量子狗 |
|---|---|---|
| A. 521 histórica | +1,5344 | −1,0178 |
| B e D. 524 completa, entrada e saída recalculadas | Não compra até 03:44:15. Depois, dados insuficientes | Não compra até 11:01. Depois, dados insuficientes |
| C. Entrada histórica forçada, saídas da 524 | **+1,8985**, com venda final às 03:44:45 | **−1,0262**, com venda às 10:33:48 |
| E. Dados insuficientes | O instante exato da venda final entre 03:44:15 e 03:44:45 | O instante exato da venda entre 10:33:18 e 10:33:48 |

Os cenários B e D dão o mesmo resultado, porque sem entrada não há saída para recalcular. No cenário C, a 524 teria consultado o monitor a cada 5 segundos, e essas respostas não existem. O valor usa a primeira cotação do motor que ficou gravada.

## A. GMC: Momentum, perfil Moderado, US$ 5

### Entrada

| Hora | 521 | 524 |
|---|---|---|
| 03:23:45 | Em observação, a US$ 0,001098 | Igual |
| 03:23:55 | Vai para a fila com a foto de US$ 0,001096 | Espera: essa foto pode ser mais antiga que a do scanner |
| 03:24:00 | **Compra** com a mesma foto | Continua esperando |
| 03:24:05 | | A foto passa a valer e a ordem entra na fila |
| 03:24:10 | | Nova cotação, US$ 0,001121, com variação de −4,97% em 5 min. **Ordem perdida:** Momentum não confirmado |

A 524 tentou mais três vezes: às 03:26:10 perdeu a ordem por desvio de preço, às 03:27:10 por market cap acima do máximo, e às 03:37:56 a observação foi cancelada porque o perfil mudou.

### Cada evento da saída, com a entrada forçada

| Hora | Cotação | 521 | 524 |
|---|---|---|---|
| 03:43:46 | Scanner, 0,001289 | Mantém | Mantém |
| 03:44:06 | Monitor, 0,001836 | Vende metade | Vende metade, mesmo resultado de +1,3496 |
| 03:44:11 | Monitor, a mesma foto | Mantém | Repetida, não muda nada |
| 03:44:15 | Scanner, 0,001289 | **Vende o resto pelo trailing** | **Recusa:** é a foto das 03:43:46, 29 segundos mais velha |
| 03:44:16 | Shadow, 0,001442 | Não participa | Não participa. É só evidência de que o preço já era outro |
| 03:44:45 | Scanner, 0,00146 | Já vendida | Vende o resto pelo trailing, +0,5490 |

A venda final da 521 usou um preço que não era mais o do mercado. Comparada com a próxima cotação gravada, a diferença foi de US$ 0,3641 a menos. Em outro caso o erro poderia favorecer.

## B. 量子狗: Narrativa, perfil Agressivo, US$ 5

**Qual foi a justificativa exata da entrada?** Às 10:20:50, preço de US$ 0,0005005, volume de US$ 3.127 em 5 minutos, 28 compras e 19 vendas, variação de +1,28%, estrutura "Alta HH/HL", preço confirmado em duas fontes e pontuação 43. A nota de narrativa era 65, e o mínimo é 65.

**O que mudou depois das rejeições?** Houve 97 decisões gravadas sobre o contrato desde 08:50. As recusas foram por falta de Momentum, estrutura de baixa, falta de setup, permissões não verificadas, concentração no maior endereço e espera de GoPlus ou RPC. Duas coisas mudaram: às 10:16 a estrutura passou de baixa para alta, e às 10:20:49 a nota de narrativa chegou a 65, porque o volume cresceu 52% de um ciclo para o outro.

**Por que foi classificada como Narrativa?** A nota é uma heurística de mercado: 40% pela parcela do volume do grupo, 35% pela atividade, 15% pelo crescimento e 10% pelo tamanho do grupo. O grupo, "Animais / cultura", vem do nome do token. O setup Momentum não valia, porque a razão de volume entre os últimos 6 minutos e os 6 anteriores era 0,42.

**Que evidência social existia?** Nenhuma. O J7 estava desligado e não havia notícia associada. "Narrativa" aqui não significa que alguém falava do token.

**O perfil Agressivo influenciou?** Sim, foi decisivo. A pontuação 43 só passa no Agressivo, que pede 35. O Moderado pede 45, e o Conservador, 55.

**Comprou durante perda de força?** Sim. O preço caiu de 0,0005194 para 0,0005004 (−3,7%) nos 30 segundos antes da entrada. Às 10:21:15, a cotação nova já era 0,000493, com −4,75% em 5 minutos.

**A saída foi na primeira cotação válida que atingiu o stop?** Sim. Às 10:33:06, com 0,0004382, a perda líquida era de 19,46%, abaixo do stop de 20%. A cotação seguinte, 0,0004334, dava 20,36%, e a venda saiu 1,2 segundo depois de recebida.

**A 524 compraria?** Não nesse momento. Ela entraria na fila às 10:21:05 e perderia a ordem às 10:21:15, por Momentum não confirmado. Também não compraria até 11:01. A observação aberta às 11:01:18, a US$ 0,0003147, ficou sem cotações do monitor, então o desfecho dela é desconhecido.

## O custo da nova regra de cotações

A 524 espera quando não sabe se uma cotação é mais nova que a atual. Isso vale também para o stop.

| Nas 495 cotações do motor para pools acompanhados | Quantidade |
|---|---|
| Novas | 80 |
| Repetidas | 357 |
| Antigas, recusadas | 18 |
| Ordem incerta, esperam | 40 |

Depois de uma cotação incerta, a próxima nova levou 12,6 segundos na mediana e 29,9 segundos no percentil 90. **Um stop da 524 pode agir até cerca de 30 segundos depois do da 521.** No 量子狗 forçado, isso custou US$ 0,0084. Em uma queda forte, pode custar mais. Nenhum stop, alvo ou valor de entrada foi mudado por causa disso.

## Testes permanentes

Ficam em `tests/Operacoes521.cs`, com contratos fictícios e só os campos públicos de mercado:

- `524 operacao GMC entrada`: a foto incerta não confirma, e a queda seguinte cancela a ordem.
- `524 operacao GMC saida`: a foto antiga não vende. Com ela aceita, a conta dá +1,53442379330771, igual à 521.
- `524 operacao quantico entrada`: a mesma foto da ordem não executa. Com nota 64 não há setup.
- `524 operacao quantico saida`: 19,46% não vende, 20,36% vende com −1,01782458350534, e a cotação incerta espera a leitura seguinte.

## O que não dá para concluir

- Se a 524 teria comprado algum dos dois tokens mais tarde.
- Se as regras novas melhoram o resultado. Duas operações não bastam.
- O preço exato das vendas forçadas, pela falta de leituras do monitor depois da venda histórica.
