# Proteção emergencial das saídas

27/12/2026. Estudo independente, sobre a build 525. **As quedas são simuladas. Nenhuma venda do agente mudou.** As esperas e os atrasos das fontes foram medidos.

Nas tabelas, "524 original" é a regra de cotação que a 525 também usa: o código de cotações não mudou entre as duas.

## Resultado

1. **O maior atraso não é a espera por ordem incerta.** É o próprio DEX Screener: cada resposta fica cerca de 30 s guardada por endereço consultado e já nasce uns 11 s atrás da BNB Chain. Na simulação, a espera da 524 soma cerca de 6 s a isso.
2. **Pedir prioridade só quando a cotação é incerta ajuda pouco.** A mediana entre a queda real e a venda cai de cerca de 26 s para 20 s, e a perda quase não muda.
3. **Ler o pool na BNB Chain a cada passada do monitor resolve a maior parte.** A mediana cai para cerca de 3 s, e o máximo observado foi de 8,1 s, com as fontes funcionando.
4. **Nada disso salva uma queda de 1 a 3 segundos.** Quando a venda chega, o preço já caiu.

**Recomendação:** não ligar nenhuma venda por essa leitura ainda. Primeiro, medir em uso real com o estudo que este PR traz desligado. A mudança do motor seria outra versão, com autorização própria.

**Divergência persistente, apontada pela revisão independente: confirmada.** A espera por ordem incerta não tem teto. Uma queda real pode ficar incerta enquanto o endereço em uso repetir a cópia antiga. Os detalhes estão na próxima seção.

## Divergência persistente no QuoteLedger

| Item | Resultado |
|---|---|
| **Conclusão** | **Confirmado.** Os 30 s são o tempo normal de uma cópia, não um limite |
| **Evidência** | Com o `QuoteLedger` real, uma queda de 50% ficou incerta durante 60, 120 e 300 s. Na janela real do programa, a posição foi mantida por quase 60 s e vendida assim que o endereço em uso mudou |
| **Causa raiz** | A cotação em uso só perde a preferência depois de 15 s sem confirmação. Cada repetição da mesma cópia conta como confirmação. A queda chega por outro endereço, sem prova de ordem. O scanner costuma usar um endereço novo a cada ciclo, então nem um conteúdo diferente a cada 30 s prova a ordem |
| **Quando termina** | O endereço em uso mostra outro conteúdo, ou para de responder por mais de 15 s, ou o mesmo endereço da queda muda de conteúdo |
| **Impacto** | Só ocorre se o cache do endereço em uso travar além do normal. Nesse caso a 524 espera mais que a 521, que aceitava a última resposta recebida |
| **Frequência** | Em 534 cópias acompanhadas pelo monitor nos registros, 523 duraram até 35 s, 1 até 45 s e 10 entre 45 e 60 s. Nenhuma passou de cerca de 60 s, e nas 10 mais longas o scanner não mostrava preço diferente em mais de 0,2%. **Nunca foi visto custando uma saída, mas a amostra é pequena** |
| **Correção no motor** | Nenhuma, como pedido |
| **Regressão** | Grupo `saidas: divergencia persistente`, com 264 verificações |
| **Limitação** | Pelo código, após 5,5 min sem mudança e com negócios a cotação vira "congelada". A posição fica sem avaliação e novas compras param, mas ela também não é vendida |

Comparação no simulador, com queda de 50% em 10 s e cache travado. **Mediana / máximo até vender, em segundos:**

| Situação | 521 | 524 original | Prazo de 35 s | BNB Chain no alarme | BNB Chain contínua |
|---|---|---|---|---|---|
| Cache congelado por 60 s | 27,6 / 47,6 | 59,9 / 62,6 | 58,7 / 62,6 | 27,7 / 47,8 | 3,4 / 7,7 |
| Cache congelado por 120 s | 27,6 / 47,6 | 119,9 / 122,5 | 64,5 / 90,7 | 27,7 / 47,8 | 3,4 / 7,7 |
| Cache congelado por 300 s | 27,6 / 47,6 | 299,8 / 302,5 | 64,5 / 90,7 | 27,7 / 47,8 | 3,4 / 7,7 |
| Cache congelado por 120 s e cotação errada por 70 s | 600 vendas falsas em 600 | 3 vendas falsas em 600 | 395 vendas falsas em 600 | 3 vendas falsas em 600 | 3 vendas falsas em 600 |

- **Prazo de 35 s** é uma regra sem consulta extra: aceita a queda depois de duas cotações incertas, se a cópia em uso já passou da vida normal. Ela limita a espera, mas vende em falso quando a cotação errada persiste.
- **A leitura da BNB Chain no alarme** encerra a divergência mais cedo e não criou nenhuma venda falsa além das 3 que a 524 já faria.

**Recomendação para uma versão futura, com autorização própria:** quando a queda ficar incerta, confirmar pela BNB Chain. O prazo sozinho não é seguro. Até lá, o estudo ligado passa a gravar `estudo_divergencias.csv`, com cada divergência que durar mais que uma cópia normal.

## O que há no PR

| Parte | Onde | Muda o agente? |
|---|---|---|
| Leitura do pool na BNB Chain, regra de confirmação e estudo ao vivo | `src/69-ProtecaoSaidas.cs` | Não |
| Idade real, cópias congeladas, qualidade das fontes e placar das políticas | `src/69-QualidadeCotacoes.cs` | Não |
| Opção em Configurações, **desligada por padrão**: "Estudo das saídas (só mede, não vende)" | uma linha em `src/54` e outra em `src/67` | Não. Ligado, faz consultas a mais |
| Aviso de cotação registrada, que o estudo escuta | `src/01`, em `DiagnosticsLog.Quote` | Não |
| Simulador de quedas e testes | `tests/ProtecaoSaidas.cs` | Não vai para o programa |

**Nenhum arquivo de decisão mudou em relação à 525.** O estudo tem relógio próprio. A ligação que existia no monitor (`src/24`) foi retirada.

### O que o estudo registra quando ligado

| Pedido | Como mede | Arquivo |
|---|---|---|
| Resposta repetida | Mesmo conteúdo de novo, contado por fonte | `estudo_fontes` |
| Cópia congelada | Conteúdo com mais de 35 s **e** pool a 3% ou mais de distância. Repetir com o pool parado não é alarme | `estudo_alertas` |
| Divergência persistente | Ordem incerta por 60 s ou mais, e fontes a 3% ou mais por 60 s | `estudo_divergencias`, `estudo_alertas` |
| Idade real da cotação | Há quanto tempo o pool teve aquele preço. É um mínimo, e só existe quando o preço se moveu 2% ou mais. Sem isso fica vazio | `estudo_cotacoes` |
| Pool correto | O contrato tem os dois tokens e a própria [fábrica da PancakeSwap](https://docs.pancakeswap.finance/developers/smart-contracts/pancakeswap-exchange/v2-contracts/factory-v2) aponta para ele. Fábrica desconhecida não confirma | `estudo_saidas` |
| Nó atrasado | Bloco com mais de 15 s, bloco que não avança por 5 s, ou 5 s atrás de outro nó | `estudo_alertas`, `estudo_fontes` |
| Queda de liquidez | Produto das reservas cai 10% ou mais em 2 minutos. Vendas não reduzem esse produto, só a retirada. Só em pools V2 | `estudo_alertas` |
| Queda, detecção e saída | Primeira leitura além da regra, decisão de cada política e venda real do agente | `estudo_politicas` |
| Falsos positivos e negativos | A queda é real se durar 3 leituras seguidas, cerca de 10 s. Também vale para a venda do agente, acompanhada por até 30 s | `estudo_politicas` |
| Preço de saída, impacto e viabilidade | Reservas reais do pool V2, com taxa de 0,25%. Traz também o valor uma leitura depois, que é a comparação prudente. Em V3 fica "ND" | `estudo_politicas` |
| Disponibilidade, latência e custo | Por fonte, a cada 5 minutos, com o tempo gasto na interface | `estudo_fontes`, `estudo_custo` |

As políticas comparadas ao vivo são: agente, BNB Chain no alarme, BNB Chain contínua, contínua com segunda leitura e prazo de 35 s.

**Origem das evidências.** Dois endereços do DEX Screener contam como uma origem. Dois nós da BNB Chain também: o segundo só mostra que o primeiro não falhou. O registro traz o número de origens.

**Preço observado não é preço executável.** A estimativa não inclui disputa por bloco, falha da ordem ou bloqueio do contrato. Pela fórmula do V2, uma saída de US$ 5 tem impacto de 0,1% com US$ 10 mil de liquidez, 1% com US$ 1 mil e 4,8% com US$ 200.

Regra de confirmação: são precisas **duas evidências**. Uma é a leitura do pool na BNB Chain, com bloco de até 15 s. A outra é a própria cotação incerta, que tem outra origem, ou um segundo nó, que tem a mesma origem. Se a cadeia nega a queda, o alerta é descartado. Sem leitura, nada é decidido. Um pool cujo preço a leitura não reproduz (diferença acima de 15% em repouso) fica de fora. O Shadow não participa.

## Esperas medidas em uso real

São 284 cotações de ordem incerta, dos registros já existentes, julgadas pelo código da 524:

| | P50 | P90 | P95 | P99 | Máximo |
|---|---|---|---|---|---|
| Espera até a próxima cotação aceita | 15,4 s | 26,7 s | 28,6 s | 31,4 s | 56,1 s |
| O mesmo, no simulador em mercado calmo | 11,9 s | 24,5 s | 26,8 s | 29,8 s | 33,8 s |

- O máximo de 56,1 s é de um pool que o monitor deixou de acompanhar. Outra cotação ficou **sem confirmação** até o fim do registro.
- Nenhum desses valores é um limite. A espera pode durar mais, como mostra a seção anterior.
- Os registros são da 521 e de versões anteriores. O endereço consultado foi reconstruído. Onde isso não foi possível (cerca de 22% das linhas, quase todas da busca e do Shadow), a cotação foi tratada como de outro endereço.
- O simulador espera um pouco menos que a realidade, então seus atrasos da 524 podem estar subestimados.

**Queda verdadeira ou falsa.** Das 284, 207 mudavam o preço em menos de 1%. Das 39 que mostravam queda de 1% ou mais:

| Queda mostrada | Casos | Confirmada (ao menos metade) | Falsa (o preço não caiu) | Entre as duas |
|---|---|---|---|---|
| 1% ou mais | 39 | 31 | 6 | 2 |
| 3% ou mais | 10 | 8 | 2 | 0 |
| 5% ou mais | 5 | 3 | 2 | 0 |

A cotação incerta costuma estar certa, mas nem sempre. Aceitá-la sem confirmação seria um erro, e a amostra de quedas grandes é pequena demais para uma taxa.

## Atraso das fontes, medido ao vivo

Uma sessão de 11 minutos em um único pool, só com consultas públicas:

- O conteúdo novo do DEX Screener corresponde ao pool de cerca de 11 s antes. A maior parte ficou entre 5 e 16 s.
- Cada endereço renova a cada 30 a 31 s, e dois endereços do mesmo pool têm fases diferentes. É essa a origem da ordem incerta.
- Em uma medição anterior de 150 s, a cadeia mostrou uma queda de 17% que, mais de 30 s depois, ainda não aparecia no DEX Screener.
- O cabeçalho HTTP `Age` informa a idade da cópia. A primeira resposta costuma vir sem ele. Repetir a consulta em seguida trouxe o valor em 46 de 46 vezes. **Falta de `Age` não significa cotação nova.**
- Leitura do pool em um nó público: P50 de 140 ms, P90 de 150 ms, P95 de 180 ms, P99 de 880 ms e máximo de 1.370 ms.

## Quedas simuladas

São 300 simulações por célula, com fases sorteadas. Posição de US$ 5 com custos, stop de 20% e trailing de 12 pontos, que são os padrões do agente. Cada célula traz **mediana do atraso / máximo do atraso, em segundos / perda média entre o cruzamento da regra e a venda, em pontos do valor da posição**. A tabela completa, com P90, P95, P99, trailing e as oito políticas, está em `protecao-saidas/quedas.csv`, nos arquivos do projeto.

"Durante N segundos" pode ser lido de dois jeitos, e os dois foram testados.

### A queda leva N segundos e fica

| Queda | Política | 1 s | 3 s | 5 s | 10 s | 15 s | 30 s | 60 s |
|---|---|---|---|---|---|---|---|---|
| 20% | 524 original | 25,8 / 47,4 / 6,1 | 25,9 / 49,3 / 6,8 | 26,1 / 50,1 / 6,9 | 27,9 / 46,7 / 7,0 | 28,3 / 48,2 / 7,0 | 25,9 / 48,6 / 7,1 | 28,4 / 46,7 / 6,6 |
| 20% | BNB Chain no alarme | 20,0 / 43,6 / 6,1 | 19,2 / 42,3 / 6,8 | 19,5 / 42,9 / 6,9 | 19,5 / 42,9 / 7,0 | 21,5 / 41,2 / 7,1 | 18,9 / 37,4 / 6,8 | 15,9 / 36,7 / 4,9 |
| 20% | BNB Chain contínua | 2,8 / 7,5 / 6,1 | 3,3 / 7,4 / 6,8 | 3,3 / 7,0 / 6,6 | 2,7 / 6,2 / 5,2 | 3,5 / 7,0 / 4,5 | 3,4 / 6,6 / 2,3 | 3,4 / 7,5 / 1,1 |
| 30% | 524 original | 26,0 / 47,6 / 15,2 | 26,1 / 49,9 / 16,7 | 25,8 / 49,1 / 16,9 | 26,0 / 49,0 / 17,1 | 27,9 / 46,7 / 17,1 | 27,7 / 48,4 / 16,7 | 25,0 / 46,0 / 12,6 |
| 30% | BNB Chain no alarme | 20,1 / 43,8 / 15,2 | 19,6 / 43,0 / 16,7 | 19,0 / 42,1 / 16,9 | 19,7 / 41,8 / 17,1 | 19,5 / 42,9 / 17,1 | 19,3 / 38,5 / 15,4 | 17,7 / 37,3 / 9,2 |
| 30% | BNB Chain contínua | 2,7 / 7,7 / 15,3 | 3,1 / 8,1 / 15,7 | 3,3 / 8,1 / 14,6 | 3,4 / 6,9 / 10,0 | 2,7 / 6,2 / 6,1 | 2,9 / 7,0 / 3,2 | 3,1 / 6,5 / 1,6 |
| 50% | 524 original | 26,1 / 47,8 / 35,4 | 25,8 / 47,2 / 36,7 | 26,1 / 49,9 / 37,0 | 26,0 / 50,8 / 37,3 | 26,0 / 49,5 / 37,1 | 27,8 / 49,7 / 33,8 | 26,9 / 48,1 / 22,4 |
| 50% | BNB Chain no alarme | 20,2 / 44,0 / 35,4 | 20,0 / 43,5 / 36,7 | 19,6 / 43,0 / 37,0 | 19,1 / 41,7 / 37,3 | 19,7 / 42,2 / 36,9 | 18,9 / 43,2 / 30,6 | 18,7 / 41,1 / 16,6 |
| 50% | BNB Chain contínua | 2,8 / 7,8 / 35,5 | 2,9 / 7,3 / 32,2 | 3,1 / 8,1 / 27,5 | 3,3 / 7,7 / 17,2 | 3,4 / 6,3 / 11,2 | 3,2 / 7,0 / 5,6 | 3,4 / 6,0 / 2,8 |
| 80% | 524 original | 26,2 / 47,9 / 64,8 | 26,0 / 47,5 / 66,9 | 26,0 / 50,4 / 67,1 | 25,8 / 49,6 / 67,5 | 25,9 / 48,9 / 67,0 | 26,5 / 48,5 / 57,7 | 28,3 / 48,2 / 37,3 |
| 80% | BNB Chain no alarme | 20,3 / 44,1 / 64,8 | 20,1 / 43,8 / 66,9 | 20,0 / 43,5 / 67,1 | 19,4 / 42,7 / 67,5 | 18,8 / 41,8 / 66,5 | 19,5 / 41,2 / 50,9 | 21,5 / 41,2 / 28,9 |
| 80% | BNB Chain contínua | 2,8 / 7,9 / 64,8 | 2,8 / 7,6 / 56,2 | 2,9 / 7,3 / 45,3 | 3,2 / 7,7 / 26,4 | 3,3 / 7,8 / 18,5 | 3,2 / 6,4 / 8,9 | 3,5 / 7,0 / 4,6 |
| 95% | 524 original | 26,2 / 47,9 / 77,0 | 26,1 / 47,6 / 81,2 | 25,8 / 47,3 / 82,3 | 26,0 / 49,9 / 82,6 | 25,9 / 49,2 / 81,9 | 25,9 / 49,3 / 70,1 | 27,5 / 49,5 / 42,8 |
| 95% | BNB Chain no alarme | 20,3 / 44,1 / 77,0 | 20,1 / 43,8 / 81,2 | 20,0 / 43,6 / 82,3 | 19,5 / 42,9 / 82,5 | 19,1 / 42,2 / 81,3 | 19,7 / 42,0 / 61,9 | 18,6 / 42,8 / 33,6 |
| 95% | BNB Chain contínua | 2,8 / 7,9 / 77,0 | 2,8 / 7,7 / 67,8 | 2,9 / 7,4 / 54,3 | 3,1 / 8,0 / 30,6 | 3,4 / 7,3 / 21,9 | 3,5 / 7,1 / 10,8 | 3,4 / 6,6 / 5,5 |

A queda de 10% não aciona nem o stop nem o trailing, e nenhuma política vendeu.

### A queda é instantânea, dura N segundos e volta

Cada célula traz **quanto vendeu / quanto vendeu com o preço já recuperado**.

| Queda | Política | 1 s | 3 s | 5 s | 10 s | 15 s | 30 s | 60 s |
|---|---|---|---|---|---|---|---|---|
| 20% a 95% | 524 original | 3% / 3% | 7% / 7% | 15% / 15% | 36% / 34% | 50% / 39% | 93% / 32% | 100% / 0% |
| 20% a 95% | BNB Chain no alarme | 3% / 3% | 7% / 7% | 15% / 15% | 37% / 33% | 57% / 32% | 96% / 16% | 100% / 0% |
| 20% a 95% | BNB Chain contínua | 21% / 18% | 67% / 16% | 97% / 12% | 100% / 0% | 100% / 0% | 100% / 0% | 100% / 0% |

O resultado é o mesmo de 20% a 95%, porque uma queda instantânea cruza a regra no mesmo momento. Aqui a 524 costuma vender tarde, com um preço que já não existe. A leitura contínua vende mais nessas quedas curtas, porque elas são reais no momento da leitura. **Se isso é bom depende de quantas quedas curtas voltam, e esse dado não existe.** Só a medição ao vivo pode responder.

**O resultado simulado do agente é otimista em quedas.** Como o preço da fonte está atrasado, nas quedas de 50% que ficam a venda da 524 foi registrada em média 5 pontos acima do que o pool pagaria naquele instante. Nas de 95%, 11,6 pontos.

## Falhas simuladas

Queda de 50% em 10 s, com 600 simulações. Atraso até a venda: **mediana / máximo, em segundos**.

| Situação | 524 original | Idade da cópia | BNB Chain no alarme | BNB Chain contínua | Contínua com 2ª leitura |
|---|---|---|---|---|---|
| Queda de 50% em 10 s, sem falhas | 25,9 / 50,8 | 20,3 / 41,9 | 20,1 / 41,7 | 3,4 / 7,7 | 6,8 / 11,0 |
| DEX Screener sem resposta por 60 s | 59,5 / 62,6 | 59,5 / 62,6 | 3,4 / 7,5 | 3,4 / 7,7 | 6,8 / 11,0 |
| DNS: nenhuma fonte responde por 60 s | 59,5 / 62,6 | 59,5 / 62,6 | 59,5 / 62,6 | 59,5 / 62,6 | 59,5 / 62,6 |
| BNB Chain sem resposta por 60 s | 25,9 / 50,8 | 20,3 / 41,9 | 25,9 / 50,8 | 25,9 / 50,8 | 25,9 / 50,8 |
| Cache congelado por 120 s | 119,9 / 122,5 | 28,0 / 48,0 | 27,7 / 47,8 | 3,4 / 7,7 | 6,8 / 11,0 |
| Monitor a cada 12 s | 33,4 / 50,4 | 22,5 / 42,9 | 22,2 / 42,7 | 6,2 / 13,1 | 9,6 / 16,6 |
| 90% da liquidez retirada | 26,6 / 48,1 | 20,7 / 44,5 | 20,6 / 44,3 | 3,1 / 8,1 | 6,5 / 11,7 |
| Cotação errada de −50% no scanner | 2 vendas falsas | 559 vendas falsas | 2 vendas falsas | 2 vendas falsas | 2 vendas falsas |
| Primeiro nó errado, −50% | 0 vendas falsas | 0 vendas falsas | 0 vendas falsas | 0 vendas falsas | 0 vendas falsas |
| Nós da BNB Chain 60 s atrasados | 25,9 / 50,8 | 20,3 / 41,9 | 25,9 / 50,8 | 25,9 / 50,8 | 25,9 / 50,8 |
| Primeiro nó parado por 60 s sem avisar | 25,9 / 50,8 | 20,3 / 41,9 | 25,9 / 50,8 | 25,9 / 50,8 | 25,9 / 50,8 |
| Leitura de outro pool, com preço 3 vezes maior | 25,9 / 50,8 | 20,3 / 41,9 | 25,9 / 50,8 | 25,9 / 50,8 | 25,9 / 50,8 |

Nas três últimas, a leitura da cadeia não serve e o resultado volta a ser o da 524. **Um nó parado que diz estar em dia anula a leitura contínua.** Uma versão futura precisa conferir se o bloco avança, como o estudo já faz.

## Conclusão por hipótese

| Hipótese | Conclusão | Evidência |
|---|---|---|
| A espera por ordem incerta é a causa principal do atraso | **Refutada** | Sem ela (regra da 521), a mediana simulada ainda é de cerca de 20 s, contra 26 s |
| O DEX Screener atrasa a queda | **Confirmada** | Cópia de 30 s por endereço e conteúdo cerca de 11 s atrás da cadeia |
| Prioridade só no alarme basta | **Refutada na simulação** | Ganho de cerca de 6 s, e perda quase igual |
| Leitura contínua do pool reduz o atraso | **Confirmada na simulação** | Mediana de cerca de 3 s, máximo de 8,1 s |
| Provar a ordem pela idade da cópia resolve | **Refutada** | Prova quando, não se é verdade: vendeu em 559 de 600 cotações erradas |
| Cache congelado esconde a queda | **Confirmada na simulação** | A 524 só vendeu quando o cache voltou |
| Falha de DNS geral | **Sem solução possível** | Sem fonte não há preço, e nenhuma política inventou venda |
| Um nó errado causa venda | **Refutada** | 0 vendas em 600, por causa da segunda evidência |
| A 524 barra toda cotação errada | **Refutada** | Aceitou 2 de 600. A espera julga a ordem, não a verdade |
| Scanner, monitor e interface disputam conexões | **Confirmada em teste, sem sinal no uso real** | O .NET abre 2 conexões por fonte. Com as 2 ocupadas, o monitor esperou a fila. O PR 15 já passou o limite para 8. Nos registros, as passadas ficaram em 5,0 s (P50) e 5,5 s (P99) |
| Bloquear entradas com o monitoramento comprometido | **Inconclusiva** | O agente já bloqueia quando uma posição está sem avaliação. A regra candidata só é registrada pelo estudo |

**Causa raiz:** o preço que decide a saída vem de uma única fonte, que guarda a resposta e indexa com atraso.
**Impacto:** nas quedas simuladas de 50%, a posição perde em média 33 pontos entre o cruzamento e a venda na 524, e 18 com a leitura contínua.
**Correção:** nenhuma no motor. O mecanismo está pronto e medido, à espera de dados reais e de autorização.

## Custo em consultas e reserva para o agente

A leitura contínua faz uma consulta por passada e por pool, ou seja, 12 por minuto por posição, em nós públicos e gratuitos. O estudo acompanha até 3 pools, com limite próprio de **60 consultas por minuto**.

O limite de um servidor costuma valer para o computador inteiro. Por isso, uma recusa causada pelo estudo poderia atingir o agente. As regras são:

| Fonte | Quem usa | O que o estudo faz |
|---|---|---|
| DEX Screener | Monitor de posições | **Nenhuma consulta.** Não existe código do estudo para essa fonte no programa |
| PublicNode, 1º nó do agente | Quase toda leitura de cadeia do agente | **Nenhuma consulta.** Esse nó não publica [limite por cliente](https://www.onfinality.io/en/rpc-assistant/publicnode-rate-limit) |
| Dataseed da BNB Chain, 2º nó do agente | Segunda prova de pool vazio | Só para confirmar uma queda, e uma comparação por minuto |
| NodeReal, reserva do agente | Só quando outro nó falha | Leitura principal do estudo |

- O [limite publicado](https://docs.bnbchain.org/bnb-smart-chain/developers/json_rpc/json-rpc-endpoint/) dos dois últimos é de 10 mil consultas em 5 minutos. A página não diz como elas são contadas. Se cada chamada dentro de uma consulta contar, o estudo usa no máximo cerca de 12%.
- **Primeira recusa (HTTP 429 ou erro de limite dentro da resposta): o estudo inteiro para por pelo menos 5 minutos**, em todos os nós.
- Se o agente for recusado por qualquer nó, o estudo também para e deixa os outros nós para ele.
- O estudo não começa uma passada enquanto o monitor trabalha ou o agente confirma um pool na cadeia.
- Três falhas seguidas deixam o nó em descanso por 1 minuto.

**Corrigido na revisão:** antes, o estudo lia primeiro o PublicNode, o mesmo nó principal do agente, e uma recusa parava só aquele nó. O grupo `saidas: reserva do agente` simula a recusa causada pelo estudo: ele para, o monitor segue e o agente ainda prova um pool vazio com dois nós.

No teste com servidor local, o estudo gastou cerca de 0,1 a 0,3 ms da interface por passada do monitor. Na rede real ainda não foi medido. As leituras são feitas uma de cada vez, em thread própria. **O estudo não ocupa nenhuma thread do conjunto que o monitor usa.** Antes desta correção, ocupava no máximo uma, por até 4 s em cada leitura. A memória é limitada: 6 minutos de leituras por pool acompanhado, e tudo sai quando a posição fecha.

## Testes de regressão

Doze grupos, com 617 verificações, rodam em todo PR:

- quedas, falhas, cotação errada, nó errado, nó parado e pool errado no simulador;
- **12 quedas repetidas na janela real do programa**, com a mesma venda, no mesmo passo, pelo mesmo valor;
- **mesmas decisões com o estudo ligado e desligado**: 6 mercados sorteados, com quedas, retirada de liquidez e fontes fora do ar, 150 passadas e 62 vendas iguais;
- leitura de pools V2 e V3, com nó atrasado, sem resposta e em limite, e confirmação pela fábrica;
- idade real, cópia congelada, retirada de liquidez, nós atrasados, impacto e placar das políticas;
- **recusa por limite causada pelo próprio estudo**, com o agente e o monitor seguindo;
- perda de conexão com a cadeia, limite próprio de consultas e conexões separadas;
- divergência persistente de 60, 120 e 300 s, no `QuoteLedger` e na janela real.

**Comparação com a 525:** o comparador de decisões do projeto gerou 84.076 linhas na 525 e neste PR, com os mesmos 12 mil tokens e as mesmas carteiras. Os dois arquivos são idênticos.

Para repetir as tabelas: `Testes.exe --quedas <pasta> 300`. Com `falhas` no fim, só a tabela de falhas.

## Limitações

- O caminho dos preços é inventado. A queda é uma reta, e a liquidez segue a fórmula do V2. As perdas em pontos dependem disso e não são previsão de lucro.
- O atraso de 11 s vem de um pool e de 11 minutos. Outros pools podem ser diferentes.
- A leitura contínua vendeu um pouco antes do cruzamento calculado em 123 de 21.000 quedas simuladas que ficam, pelo ruído do preço perto do limite.
- O estudo ao vivo só foi testado com um servidor local. **Nunca rodou com a rede real dentro do programa.**
- A leitura de pools V3 traz só o preço. A liquidez não é comparável à do DEX Screener.
- Pools pagos em tokens que não sejam BNB ou dólar ficam sem leitura.
- Com a venda automática ainda no DEX Screener, a proteção descrita aqui **não está ativa**.
- A queda "real" do placar é julgada pela própria BNB Chain. Se a cadeia estiver errada nas três leituras, o erro não aparece.
- As latências medidas ao vivo são do PublicNode. As da NodeReal, que o estudo usa agora, ainda não foram medidas.
- Se todas as posições fecharem e não houver candidato em observação, o estudo segue por até 30 s para julgar a venda. Fechar o programa nesse intervalo perde o caso.
- A idade real pode ser menor que a verdadeira, porque o preço pode ter passado duas vezes pelo mesmo valor.

## Como desfazer

Desligar a opção em Configurações encerra as consultas na hora. Para remover, basta reverter o PR: ele não muda o formato de carteiras, histórico ou preferências antigas. Os arquivos `estudo_*.csv` já gravados podem ficar, e versões anteriores os ignoram.
