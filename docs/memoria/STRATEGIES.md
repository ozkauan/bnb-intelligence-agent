# Regras e valores padrão

Atualizado em 27/12/2026, sobre o motor V7.4. A 524 e a 525 usam o V7.4, e a 521 usava o V7.3. As diferenças estão no fim.

Os valores são os **padrões do código**, não a configuração de ninguém. São hipóteses de teste, não recomendações. Mudar qualquer regra exige autorização e coorte nova.

## Setups

| Setup | Condição |
|---|---|
| Migrated Four.meme | Migração confirmada no contrato **e** Momentum |
| Narrativa | Nota de narrativa de 65 ou mais e volume crescendo |
| Momentum | Alta nos candles e volume dos últimos 6 candles igual ou maior que o dos 6 anteriores |
| New Pool | Pool com até 60 minutos |

Vale o primeiro que servir, nessa ordem. **"Narrativa" é uma heurística de mercado:** 40% fatia de volume do grupo, 35% atividade, 15% crescimento e 10% tamanho do grupo. O grupo sai do nome ou da descrição do token. Não prova que alguém fala dele.

## Perfis

| | Conservador | Moderado | Agressivo |
|---|---:|---:|---:|
| Liquidez mínima, US$ | 10.000 | 5.000 | 3.000 |
| Volume em 5 min, US$ | 500 | 250 | 150 |
| Oportunidade mínima | 55 | 45 | 35 |
| Market cap, US$ | 30 mil a 5 mi | 20 mil a 2 mi | 10 mil a 1 mi |
| Idade do pool, minutos | 15 a 10.080 | 5 a 4.320 | 0 a 1.440 |
| Posições | 1 | 1 | 1 |

A **carteira única** começa com US$ 300, aceita 3 posições e usa o perfil mais conservador que o token atender. As demais começam com US$ 100.

**Oportunidade, de 0 a 100:** liquidez 25 (cheia em US$ 50 mil), volume 25 (US$ 10 mil), variação 20 (30%), pressão compradora 20 e crescimento do volume 10.

## Entrada

Ordem das verificações em `Reject`. A primeira que falhar define o motivo.

1. **Mercado:** cotação com menos de 2 minutos e não congelada, pool negociável, limites do perfil, variação positiva e mais compras que vendas.
2. **Contrato:** sem honeypot, bloqueio de venda, mint, blacklist ou poderes críticos do dono. Impostos conhecidos e de até 5%.
3. **Concentração:** soma das 10 maiores carteiras comuns até 45% e criador até 10%. Percentual inválido é desconhecido.
4. **Blockchain:** código, pausa e proxy lidos no RPC. Sem resposta, espera.
5. **Gráfico:** 12 candles ou mais, sem estrutura de baixa.
6. **Transferências:** amostra mínima e sem indício de concentração coordenada.
7. **Setup** válido e custo de ida e volta menor que o stop.
8. **Preço** confirmado por segunda fonte, com até 15% de diferença.
9. **Carteira:** cotação de até 45 s, limites de risco, sem liquidez suspeita, token nunca operado nessa carteira, vaga e saldo.

Qualquer dado ausente bloqueia ou espera.

**Confirmação:** observação de 8 a 90 s, depois fila de até 45 s. As duas exigem uma **cotação realmente nova**, e as regras são refeitas a cada passo. A ordem se perde se o preço fugir mais que a tolerância de 1%.

## Saída

Verificada a cada 5 s, com cotação de até 15 s. A primeira que valer encerra.

| Ordem | Regra | Padrão |
|---|---|---|
| 1 | Alerta crítico no contrato | |
| 2 | Stop sobre o resultado **líquido** do que resta | −20% |
| 3 | Prazo do setup | 120 min |
| 4 | Liquidez abaixo de 50% da entrada | |
| 5 | Trailing, só depois da parcial | 12 pontos abaixo do pico |
| 6 | Alvo líquido: vende 50%, uma vez | +30% |

- Como o stop é líquido, os custos já consomem parte dele. Uma entrada pequena sai com uma queda de preço menor que 20%.
- Pool vazio só vira perda total com a confirmação de dois nós da BNB Chain.
- Sem imposto recente, a saída usa o último conhecido.

## Custos e risco

| Item | Padrão |
|---|---|
| Entrada | US$ 5 |
| Gas por ordem | US$ 0,06 |
| Taxa por lado | 0,8% |
| Desvio por lado | 1% |
| Impacto | Fórmula de pool V2 com a liquidez informada |
| Exposição por carteira | US$ 15 |
| Drawdown máximo | 15% |
| Perda diária | US$ 10 |
| Perdas seguidas no dia | 3 |

Os limites bloqueiam entradas. Não garantem preço de saída. Posição sem avaliação deixa o risco desconhecido e bloqueia compras. Os custos são premissas, e nenhum foi medido em transação real.

## Solana e Ethereum (rodada P2, não publicada)

Ciclo próprio, com carteira de US$ 300 por rede e os mesmos valores da tabela acima: entrada de US$ 5, até três posições, stop líquido de 20%, alvo de 30% com venda de metade, trailing de 12 pontos, 120 minutos e os três perfis. Os valores são editáveis na tela Redes, e mudar um deles abre outra coorte daquela rede.

- **Custos:** gas ou taxa lidos na rede há até 15 minutos, taxa do pool, impacto pelas reservas lidas, desvio de 1% e, onde existe, autorização, depósito e falhas. A premissa da tabela de custos é o piso.
- **Compra a mais só com:** pool de formato lido na cadeia, segundo preço de outra fonte a até 15%, 12 minutos de gráfico observado e auditoria aprovada na hora da compra.
- **Custo de ida e volta igual ou maior que o stop não compra.** Na Ethereum isso acontece com US$ 5 quando o gas sobe para perto de 2 gwei.
- **Saídas:** as mesmas da BNB, mais alerta crítico da auditoria. Sem preço por 30 minutos, a posição fica isolada, conta como perda total nos limites e não é vendida por um valor inventado.

As trocas em relação à BNB estão em [CONTRACTS-P2](CONTRACTS-P2.md#regras-de-compra-e-saída-nas-redes-novas).

## Quarentena de liquidez

Até 30 minutos de suspeita, a carteira não compra. Depois, a posição é isolada e conta como **perda total** nos limites, e outras compras só voltam se todos passarem assim. A regra completa está em [REVISAO-INTEGRACAO](../../REVISAO-INTEGRACAO.md), seção 3.

## V7.3 para V7.4

1. Observação e fila exigem cotação nova.
2. Liquidez suspeita segue a quarentena, em vez de bloquear por tempo indeterminado.
3. Criador fora de 0 a 100%, ou em 0% com até 1 holder sem prova na blockchain, bloqueia.
4. Cotação congelada não compra nem avalia.

Com as mesmas entradas fictícias, as aprovações foram de 344 para 339. Toda diferença foi um bloqueio a mais.
