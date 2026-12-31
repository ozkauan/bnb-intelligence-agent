# Confiabilidade de cotações e saídas

30/12/2026. Rodada P1, frente A. Estudo experimental, desligado de fábrica. **Nenhuma regra de compra ou de saída mudou, e nenhum arquivo de decisão foi alterado.**

## Resultado

1. **Os 539,2 s do estudo 27 não existem no arranjo atual da BNB.** Sem falhas, o p95 simulado entre a queda e a detecção é de 41 s (o Duet mediu 40,0). Com 30% das consultas sem resposta, é de 56 s. Atrasos de minutos só aparecem com uma fila única sem prioridade, que o agente não usa.
2. **Há um defeito real de isolamento.** Scanner e monitor de saídas dividem a mesma pausa do DEX Screener. Um HTTP 429 recebido pelo scanner cala o monitor, mesmo que ele não tenha sido recusado. Com `Retry-After` de 300 s, a detecção vai a 283 s no p95. Em cerca de 26 horas de uso real da 521 o DEX Screener não devolveu nenhum 429, então o risco está provado no código, e não na instalação.
3. **Separar as filas resolve a recusa que atinge só o scanner.** Contra a queda da própria fonte, só uma origem independente ajuda: ler o pool na BNB Chain.
4. **Um candle com casas decimais erradas entra na estrutura do gráfico.** Confirmado no agente atual com dado simulado. A conferência nova acha o erro, mas só anota.

Corrigir os itens 2 e 4 no motor muda decisões. Fica para uma versão com autorização e coorte novas.

## O que foi medido no uso real

Agregado de uma sessão da 521, sem dados de operações.

| Medida | p50 | p95 | p99 | Máximo |
|---|---:|---:|---:|---:|
| Intervalo entre respostas de uma posição aberta (s) | 5,0 | 5,2 | 5,2 | 8,6 |
| Tempo com o mesmo conteúdo (s) | 10,2 | 30,1 | 35,7 | 65,1 |
| Latência do DEX Screener (ms) | 170 | 227 | 396 | 12.031 |
| Latência do PublicNode (ms) | 143 | 313 | 668 | |
| Latência da GoPlus (ms) | 347 | 736 | 1.006 | |
| Latência da GeckoTerminal (ms) | 219 | 430 | 531 | |

Nenhuma posição ficou mais de 15 s sem resposta. O DEX Screener recebeu 31.764 consultas, com pico de 36 por minuto. A GeckoTerminal recusou 79 com HTTP 429. O Honeypot.is teve 229 esgotamentos de tempo.

## Simulação de falhas

Queda de 50% em 10 s, 1.000 simulações por linha, com o livro de cotações e a regra de saída reais. Atraso no p95, em segundos.

| Falha | Agente atual | Filas com prioridade | Filas e BNB Chain |
|---|---:|---:|---:|
| Nenhuma | 41 | 41 | 41 |
| 30% das consultas sem resposta | 56 | 44 | 31 |
| 429 só ao scanner, espere 60 s | 57 | 41 | 41 |
| 429 só ao scanner, espere 300 s | 283 | 41 | 41 |
| 429 a todos, espere 300 s | 285 | 286 | 11 |
| 429 a todos, espere 900 s | 855 | 856 | 11 |
| Fonte fora do ar por 120 s | 114 | 114 | 12 |
| Fonte fora do ar por 600 s | 572 | 570 | 10 |
| Fonte e BNB Chain fora do ar por 120 s | 114 | 114 | 114 |
| Três redes, 300 candidatos cada, cota de 60 por minuto | 43 | 41 | 41 |

Nenhuma venda falsa e nenhuma posição sem venda nesses casos. A fila única sem prioridade dá 46 s com uma rede, 997 s com uma rede e 30% de falhas, 61 s com três redes e 2.668 s com três redes e 30% de falhas, com 23 das 1.000 quedas sem venda no horizonte.

Para repetir: `Testes.exe --cotacoes <pasta> 1000`, cerca de 15 s.

## Defeitos e hipóteses

| Item | Conclusão | Evidência e causa | Situação |
|---|---|---|---|
| 539,2 s na detecção (estudo 27) | **Refutado** para a BNB atual | Tabela acima. A definição usada pelo Duet não está acessível | Sem correção a fazer |
| 429 do scanner cala as saídas | **Confirmado** no código | Pausa única por fonte. Grupo `p1 cotacoes pausa compartilhada`, no programa real | `ProviderLanes` pronto e sem uso no motor |
| Candle com casas decimais erradas distorce o gráfico | **Confirmado** com dado simulado | O candle entra em suporte, resistência e estrutura. Grupo `p1 cotacoes candles` | `CandleAudit` só anota |
| Cota dos estudos na GeckoTerminal acima da documentada | **Confirmado** | 12 por minuto, contra cerca de 5 [documentados sem chave](https://docs.coingecko.com/docs/keyless-public-api) | **Corrigido**: 5, com 4 reservados ao motor |
| Soma das redes passava da cota restante | **Confirmado** | Cada rede tinha ao menos um lugar | **Corrigido** em `src/201` |
| `Retry-After` em data era ignorado no acesso dos estudos | **Confirmado** | Só o formato em segundos era lido | **Corrigido** em `src/201` |
| O motor pede até 6 por minuto à GeckoTerminal | Causa **provável** dos 79 HTTP 429 | `GeckoRate`, em `src/12`, que é arquivo de decisão. A cota é por endereço e varia com a carga | Exige autorização |
| Troca de pool causa venda errada | **Refutado** nos casos testados | Pool novo, maior e mais barato não vende. Sumiço do pool de entrada não vende. Grupo `p1 cotacoes troca de pool` | A troca agora fica registrada |
| Salto de preço sem apoio da liquidez é comum | **Refutado** | Cerca de 0,1% de 66.055 mudanças. Quase todas são pools já esvaziados | Vira dúvida no registro |

## O que foi criado

| Arquivo | Função |
|---|---|
| `src/160` | Vigia: idade, procedência, preço congelado, divergente ou extremo, pool trocado, p50, p95 e p99 por fonte |
| `src/161` | Conferência de candles: forma, casas decimais, salto, pavio, nível, relógio e escala |
| `src/162` | Filas por uso e por fonte, com as saídas na frente. O motor não usa |
| `src/163` | Leitura do pool na BNB Chain, arquivo, exportação e relatório "Preço das posições" |

- **Chaves:** `confiabilidade_cotacoes` só escuta. `fontes` consulta a BNB Chain. As duas vêm desligadas.
- **Registros:** `posicao_sem_preco` (uma linha por período terminado e por carteira, com a causa), `cotacao_duvida`, `pool_mudou` e `candles_auditoria`. Leitura nova: `cotacao_situacao`.
- **Sem preço confiável** quer dizer mais de 15 s sem cotação aceita, o mesmo limite do motor. Programa parado é uma causa própria.
- **Fontes independentes:** os dois endereços do DEX Screener são uma origem só. Dois nós da BNB Chain também. DEX Screener e BNB Chain são duas.

## Testes

- 12 grupos novos, `p1 cotacoes …`: períodos sem preço, dúvidas, candles, alarmes falsos, filas, pausa compartilhada, troca de pool, outra fonte, acesso web, mesma carteira, arquivo e telas, e simulação.
- Em 4.000 séries de candles boas, nenhum alarme falso. Em 4.000 erros plantados de casas decimais, todos achados.
- Suíte completa no Linux, em seis partes: um grupo antigo, `526 marcadores e operacoes`, falhou uma vez. **Causa confirmada, no teste:** ele lia o histórico antes de gravados os eventos que a leitura das sessões antigas põe na fila. Com um atraso forçado, o teste antigo falha sempre do mesmo jeito e o corrigido passa. O programa não mudou.
- `--decisoes` e `--decisoes-estudos`: 84.076 linhas idênticas às da 527. O código da parte de decisão continua `10463bed6ef8e08c`.
- O resultado do Windows está no pull request.

## Custo

Uma hora simulada de uso (`--consumo 60`), com a rede falsa:

| Modo | Tela, média por ciclo | Memória | Disco |
|---|---:|---:|---:|
| Tudo desligado | 2,00 ms | 1,0 MB | 1 KB |
| Como entregue | 2,12 ms | 0,3 MB | 185 KB |
| Todos os estudos ligados | 2,45 ms | 0,6 MB | 185 KB |

A escuta desta frente gastou 9 ms ao todo, no pior caso 0,4 ms. Esse teste não tem posições abertas. Com a chave `fontes` ligada, cada pool em posição gera uma leitura por minuto na BNB Chain, ou uma a cada 15 s enquanto está sem preço. O arquivo do estudo é um resumo por dia, de até 60 dias, sem endereços. O código novo soma 44 KB.

## Limites

- Os arquivos dos estudos 27 e 34 do Duet não estavam acessíveis, só o resumo em PDF.
- A simulação supõe que os nós da BNB Chain respondem durante a queda da fonte. Só um caso derruba os dois. A leitura não foi testada na rede real.
- Os casos de recusa e de fonte fora do ar põem a queda dentro da falha. Medem o pior momento, e não a frequência.
- Os erros de candle são plantados: não há registro real de um candle com casas decimais erradas. O acerto de 100% vale para esses erros.
- O apoio da liquidez usa a conta de pool V2. Em pool V3 a dúvida é mais fraca.
- A página do DEX Screener consultada não informa a cota da rota de tokens. O valor em uso vem de terceiros.
- Detectar antes não prova rentabilidade. Uma queda de 1 a 3 s continua fora do alcance.

## O que espera autorização

1. Filas separadas para o monitor de saídas. É a mudança com melhor retorno e menor risco, porque não cria venda nova: só deixa o monitor perguntar.
2. Baixar o limite do motor na GeckoTerminal de 6 para 5 ou menos por minuto.
3. Leitura da BNB Chain como segunda origem para as saídas, depois de medir com o estudo ligado.
4. Tirar da análise o candle com unidade errada.
