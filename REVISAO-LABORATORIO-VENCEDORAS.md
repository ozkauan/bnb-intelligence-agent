# Revisão: laboratório de posições vencedoras

Frente C do pedido de 27/12/2026. Experimental e independente: não precisa entrar na versão 524. Parte da branch do PR 16, que já tem a cobertura e os custos corrigidos. Não muda o motor, as saídas, os limites nem o número da build.

## Resumo

| Hipótese | Situação | Evidência |
|---|---|---|
| A venda final de uma vencedora pode deixar alta para trás | **Confirmado em casos**, sem frequência conhecida | As duas vencedoras do diagnóstico subiram mais de 20% depois da venda final |
| Sair antes foi um erro | **Refutado como regra** | Nos tokens rejeitados do Shadow, 10 de 24 vencedoras caíam mais de 20% 30 minutos depois, e 2 de 24 subiam |
| Manter uma parcela melhora o resultado | **Inconclusivo** | Melhora nas duas vencedoras do agente. Piora ou empata em quase todas as 25 vencedoras do Shadow |
| Existe uma gestão para adotar | **Não** | O mínimo é 60 operações no desenvolvimento e 30 na validação. Nenhuma origem chega lá |

**Recomendação: manter 50% e 50%** e deixar o laboratório acumular capturas.

## As dez formas

As porcentagens são da quantidade comprada. Os valores foram fixados antes de olhar qualquer resultado e não foram ajustados depois.

| Forma | Regra |
|---|---|
| Atual | Metade no alvo de 30%, metade no trailing de 12 pontos |
| Moonbag 10% | 50% no alvo, 40% no trailing, 10% continuam |
| Moonbag 20% | 50%, 30%, 20% |
| Moonbag 30% | 40%, 30%, 30% |
| Recuperar o capital | No alvo, vende o que devolve o valor da entrada depois de gás, taxa, imposto, desvio e impacto. O resto continua |
| Trailing por volatilidade | Distância de duas vezes a oscilação usual de 10 minutos, entre 8% e 40% do pico. Com menos de 5 minutos de dados, vale o trailing atual |
| Trailing por estrutura | Sai ao perder o menor fundo dos 5 minutos anteriores. Precisa de 4 deles |
| Saída por liquidez | Como a atual, e vende 25% se a liquidez cair 15% do pico, e o resto se cair 30% |
| Reentrada | Depois do trailing, uma nova entrada se o preço passar do pico, com sinal, confirmação e execução em três fotografias diferentes |
| Segunda onda | Depois da parcial, meia entrada se o preço recuar 5% e passar do pico, com a mesma confirmação |

A compra, o stop de 20%, o alerta de contrato, a queda de 50% da liquidez e o prazo são os do agente em todas.

### Quando a parcela que continua termina

O primeiro destes que acontecer:

1. Alerta do contrato ou venda bloqueada. Com venda bloqueada, a parcela vale zero.
2. Liquidez abaixo da metade da entrada.
3. Stop de 20% sobre o custo da própria parcela, com o gás dela.
4. Preço 40% abaixo do pico.
5. Mais de 90 segundos sem preço válido: vende na primeira cotação que voltar.
6. Prazo de 120 minutos contado da compra. Nada fica aberto por mais tempo do que o agente já aceita.

Acima de 120 segundos sem captura, o resultado é **desconhecido**, não estimado. A tela mostra ao lado o pior caso, em que tudo o que faltou vale zero. Se a parcela não paga a própria ordem, ela sai junto com o trailing.

A parcela **não é livre de risco**, nem depois de recuperar o capital: ela pode voltar a zero, e esse lucro já existia.

## O que a tela mostra

**Laboratório › Posições vencedoras.** Roda em segundo plano sobre as capturas, com a carteira e a origem escolhidas na aba Estratégias. Exporta CSV.

![Posições vencedoras, com dados fictícios](docs/interface/54-laboratorio-vencedoras.png)

| Pedido | Onde |
|---|---|
| Gás, impostos, taxas, desvio e impacto | Recalculados em cada ordem. Médias na tela, separados no CSV |
| Expectativa e profit factor | Líquido médio e fator de lucro |
| Drawdown, exposição e liquidez | Conta simplificada da carteira. A liquidez de cada momento entra no impacto de cada ordem |
| Custo de oportunidade | Capital vezes tempo e compras que ainda caberiam nos limites |
| PNL realizado e não realizado | Colunas de recebido e aberto no CSV |
| Lucro máximo, devolução, MFE e MAE | Maior resultado visto, mediana devolvida, maior alta e maior queda do preço |
| Capital recuperado e perda total | Operações em que as vendas já tinham pago a entrada, e parcelas vendidas por no máximo 10% do que valiam |
| Captura de continuações | Em quantas altas de 20% depois da venda da atual a forma ainda tinha tokens |
| Melhorou e piorou | Quantidade e soma, separadas |
| Depois da venda | 5, 15, 30, 60 e 120 minutos, com o número de casos observados |

**Validação no tempo.** Os primeiros 70% escolhem uma única forma, e só ela é conferida nos 30% finais. As outras ficam ocultas na tela e no CSV. O limite fica mais rígido a cada nova consulta, por hora e não por operação. É o critério já revisado da aba Estratégias.

## Medição com o diagnóstico

O ZIP não traz as capturas do Replay. O comando `Testes.exe --vencedoras <sessão> <saída>` usa os registros de cotação, com **uma fonte por caso**, porque misturar duas fontes parece movimento de preço.

### As três operações do agente

Resultado líquido em porcentagem da entrada. Enquanto o agente tinha a posição, só valem as cotações do monitor. Depois da venda, só restou o scanner.

| Forma | A | B | C, até o fim do ZIP |
|---|---:|---:|---|
| Atual | +38,0% | −20,5% | +43,7% |
| Moonbag 10% | +42,1% | igual | aberta: +29,2% garantidos, +56,1% com o aberto |
| Moonbag 20% | +47,5% | igual | aberta: +14,6% garantidos, +69,6% com o aberto |
| Moonbag 30% | +49,7% | igual | aberta: −1,2% garantidos, +81,9% com o aberto |
| Recuperar o capital | +61,6% | igual | aberta: 0% garantido, +86,0% com o aberto |
| Trailing por volatilidade | +51,1% | igual | aberta: −27,8% garantidos, +111,5% com o aberto |
| Trailing por estrutura | +40,6% | igual | +43,7% |
| Saída por liquidez | +38,0% | igual | +43,7% |
| Reentrada | +27,1% | igual | sem desfecho |
| Segunda onda | +38,0% | igual | +43,7% |

- "Garantido" é o que já tinha sido vendido, menos a entrada. O aberto é uma estimativa na última cotação e não é lucro.
- **A não repete o resultado registrado, de +30,7%.** A 521 vendeu com uma fotografia antiga do scanner. Só com o monitor, a saída acontece depois e melhor. A reconstrução oficial das operações está no PR 15.
- C repete o resultado registrado.
- A reentrada piorou A: comprou mais caro e terminou no prazo.
- Três casos não são amostra. **Nenhum parâmetro foi ajustado a eles.**

### Tokens rejeitados do Shadow

São 111 tokens com impostos verificados. O agente **não comprou** nenhum. Isto mede as formas de gestão em um mercado pior do que o que o agente aceita e não descreve a carteira. Das 73 operações simuladas com desfecho, 26 chegaram ao alvo.

Diferença para a atual, só nas vencedoras com desfecho nas duas formas:

| Forma | Pares | Diferença média, % da entrada | Melhorou | Piorou | Parcela perdida |
|---|---:|---:|---:|---:|---:|
| Moonbag 10% | 25 | −3,7% | 0 | 9 | 6 de 9 |
| Moonbag 20% | 25 | −7,4% | 0 | 9 | 6 de 9 |
| Moonbag 30% | 25 | −6,1% | 3 | 22 | 8 de 11 |
| Recuperar o capital | 25 | −9,8% | 16 | 9 | 18 de 25 |
| Trailing por volatilidade | 25 | −11,4% | 0 | 6 | não se aplica |
| Trailing por estrutura | 26 | −1,9% | 2 | 6 | não se aplica |
| Saída por liquidez | 26 | 0,0% | 0 | 0 | não se aplica |
| Reentrada | 21 | 0,0% | 0 | 0 | não se aplica |
| Segunda onda | 26 | 0,0% | 0 | 0 | não se aplica |

- A causa é a queda para perto de zero em uma única leitura. Trailing e saída por liquidez não ajudam quando não existe cotação no meio da queda.
- Recuperar o capital melhora mais casos do que piora, mas perde na média, porque cada perda é maior que cada ganho.
- 31 dos 111 têm lacuna acima de 120 segundos, 28%, mais que o máximo de 20% do laboratório. Um token que some costuma ser pior.
- É uma única sessão de cerca de dez horas, com um só regime de mercado.

## Testes

Dez grupos `vencedoras`, com dados fictícios, salvo os preços das três operações, sem endereço nem horário.

| Teste | O que prova |
|---|---|
| `igual ao agente` | 600 caminhos: a forma atual é idêntica ao laboratório já comparado com o Replay |
| `sem futuro` | 250 caminhos em todas as formas: cortar as capturas não muda as ordens anteriores. Tudo o que se compra é vendido uma vez, e o dinheiro fecha |
| `parcelas e custos` | 50/40/10 e as demais, gás por ordem, capital devolvido ao centavo |
| `fim da parcela` | Alerta, bloqueio, liquidez, prazo, 85, 100 e 130 segundos sem preço, token que some |
| `trailing` | Limites da volatilidade, perda de estrutura, degraus de liquidez |
| `nova compra` | Fotografia repetida, rompimento falso, tolerância, imposto desconhecido, stop e alerta não reentram |
| `depois da venda` | Horizonte sem cotação fica vazio |
| `tres operacoes da 521` | O resultado registrado, até a oitava casa |
| `escolha` | Continuação real é escolhida e validada; vantagem que não se repete é recusada; token que some não favorece ninguém |
| `tela` | Não muda parâmetros, carteiras nem ordens; validação oculta também no CSV |

Suíte completa sem falhas no Linux. Decisões do motor idênticas às do PR 15 nas 84.076 linhas comparadas.

## Limites

- **A tela só rodou com dados fictícios.** A medição real usou os registros de cotação do ZIP.
- **Depois da venda, o agente não monitora o token.** As capturas ficam com o ritmo do scanner, cerca de 30 segundos. Uma queda no meio não aparece, e as formas longas parecem melhores do que seriam.
- **Viés de sobrevivência:** a captura acompanha cada token por 165 minutos, e um token que some fica sem desfecho. Por isso o pior caso aparece ao lado, e mais de 20% sem desfecho impede qualquer conclusão.
- Os horizontes de 60 e 120 minutos ficam muitas vezes vazios. O acompanhamento não foi ampliado, porque gastaria consultas das APIs.
- A carteira desta aba é a conta simplificada: uma posição por operação, com o capital inteiro até o fim. Não vê a perda aberta nem a exposição extra da segunda onda.
- O motor proíbe operar o mesmo token duas vezes na mesma carteira. Reentrada e segunda onda exigiriam mudar essa regra, que é uma decisão do Kauan.
- A volatilidade inclui a própria queda recente, o que afasta o trailing justamente quando o preço cai. É a definição usual, e foi mantida sem ajuste.
- São dez formas. Com tantas tentativas, a melhor parece boa por sorte. É por isso que só uma é validada.
