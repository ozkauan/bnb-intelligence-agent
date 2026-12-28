# Inteligência analítica e comparação de versões

Frente C, no PR 18, sobre a build 525 e os contratos de dados do PR 23. Paper Mode. Nada foi publicado e nenhuma decisão do motor mudou. As telas e os testes usam só dados fictícios; os números da seção 1 vêm de um diagnóstico da build 521, só com totais do Shadow.

## 1. Auditoria das rejeições (regras R3)

As decisões da R2 continuam iguais. Mudaram os nomes, para as sete classes pedidas, e entraram medidas do que veio depois. Duas categorias extras permanecem: "Rejeição provavelmente correta" (cobertura parcial, pedida na auditoria anterior) e "Sem acompanhamento por falta de vaga".

- **O que se mede:** maior alta e maior queda com a hora de cada uma, liquidez no topo e a menor vista, volume, custo de ida e volta, impacto, desvio, se a entrada e a saída eram viáveis e o resultado de uma estratégia fixa.
- **Estratégia fixa:** vende tudo no primeiro stop, no alvo confirmado por duas cotações ou no fim de duas horas. O resultado é o da cotação que decidiu a saída. O topo nunca é usado como lucro.
- **Sem informação futura:** só há resultado quando o imposto era conhecido na rejeição. Para os outros, um segundo número simula sem imposto algum. Ele serve apenas para mostrar que houve perda até no melhor caso.
- **Por filtro:** cada pool conta uma vez, no motivo que o rejeitou. Filtros de segurança nunca recebem a leitura "merece investigação", mesmo quando o token sobe.

Medido no diagnóstico da 521, com 723 pools: 13 oportunidades perdidas, nenhuma potencialmente executável, 5 movimentos extremos.

| Filtro | Pools | Perdidas, entre os com desfecho | Estratégia fixa |
|---|---|---|---|
| Permissões do contrato não verificadas | 189 | 3 de 182 | -37%, em 33 contratos |
| Distribuição dos holders não verificada | 161 | 6 de 160 | -53%, em 36 contratos |
| Liquidez abaixo do mínimo | 110 | 0 de 99 | sem imposto conhecido |
| Oportunidade abaixo do mínimo | 101 | 0 de 98 | sem imposto conhecido |
| Volume abaixo do mínimo | 64 | 0 de 56 | sem imposto conhecido |
| Momentum não confirmado | 36 | 3 de 22 | sem imposto conhecido |

É uma única sessão, com regras escritas depois de vê-la: serve para levantar hipóteses, não para mudar filtros. Os filtros de mercado rejeitam antes de o imposto ser conhecido, por isso ainda não têm resultado completo.

## 2. Comparação de versões

Laboratório, Evolução. Compara builds, motores, estratégias e coortes, uma carteira por vez.

- **Fonte:** a carteira, que é o livro do dinheiro, junto com o histórico permanente, que diz a build, a configuração e a coorte de cada venda e guarda operações que a carteira já não tem. A mesma operação nunca conta duas vezes. O histórico é lido em segundo plano, só a parte nova; se falhar, a carteira continua sendo a fonte e a tela diz isso.
- **Unidade:** a posição inteira. Vendas parciais entram uma vez. Uma posição aberta em uma versão e encerrada em outra não conta para o julgamento de nenhuma das duas; o dinheiro de cada venda aparece na versão que vendeu.
- **Retorno:** soma dos resultados dividida pela soma dos valores investidos. Percentuais nunca são somados.
- **Separação:** realizado, não realizado e hipotético em linhas diferentes. O Shadow não entra em nenhum PnL.
- **Melhorou ou Piorou:** exige 20 contratos diferentes e 3 dias de cada lado, com o intervalo da diferença fora do zero (95% na medida principal, 99% nas demais), e que a conclusão resista à retirada de um único contrato.
- **Comparação incompatível:** valor por entrada, parâmetros, motor ou estratégias diferentes.
- **Sem diferença conclusiva por condição diferente:** mistura de estratégias, exposição acima do dobro, mercado diferente (medido pelos tokens rejeitados) ou mais de 10% de resultados faltando.
- **Só descritivo:** PnL total, drawdown, frequência e exposição dependem do tempo de uso e não recebem julgamento.

## 3. Relatório de evolução

Aparece na mesma tela, em `evolucao.txt` e `evolucao.csv` no diagnóstico exportado, e resumido nos relatórios automáticos. Traz o que mudou, o que melhorou e piorou, problemas que persistem, filtros a investigar, hipóteses sem dados, amostras e limitações. Só aponta hipóteses.

## 4. Tamanho da entrada

Laboratório, Tamanho da entrada. Refaz os custos das posições encerradas para US$ 5, 10, 15, 25 e 50, com os mesmos preços. Exige 60 contratos em 7 dias, resultado positivo comprovado, duas metades positivas, liquidez registrada em 90% das posições, saída com impacto de até 2% em 95% delas, drawdown projetado dentro do limite e exposição que caiba no limite atual. O valor de US$ 5 não é alterado e nada entra no PnL. O laboratório do PR 16 responde outra pergunta, com replay de saídas diferentes, e não foi incorporado.

## 5. Testes

- Suíte completa no Linux: 297.156 verificações, já com o histórico permanente do PR 23, nenhuma falha. A do Windows está na verificação do PR 18.
- Decisões contra a build 525: 12.000 tokens fictícios em 4 carteiras e 1.954 operações, 84.076 linhas idênticas.
- Sete grupos `evolucao`: posições parciais entre builds, posições abertas na atualização, registros ausentes e repetidos, PnL e patrimônio conferidos com o livro, Shadow separado, leituras e tamanho da entrada.
- Desempenho no Linux, 12 posições por dia: com 365 dias (13.140 registros), a tela leva 253 ms, a exportação 439 ms e a memória cresce 5,5 MB. O arquivo exportado tem menos de 30 KB.
- Telas verificadas em 1366×768, 1920×1080 e 2560×1440 com escala de 150%.

## 6. Limitações

- O tempo de reação nas saídas não é registrado pelo programa. A linha existe e fica sem dado.
- Builds antigas só são reconhecidas quando a ficha da posição ou a hora de uso as comprova. As outras aparecem como "Não registrada".
- Os intervalos são aproximados com poucas dezenas de posições e ganhos muito desiguais. Versões rodam em períodos diferentes, então a diferença é associação, não causa.
- Um tamanho diferente também mudaria os momentos de saída. O indicador não simula isso.
- Nada foi testado com APIs ao vivo nem no computador do Kauan.

## 7. Risco, validação e reversão

- Risco baixo no motor: só dois arquivos de decisão mudam (19 e 25), apenas para ligar o acompanhamento das rejeições. A equivalência está declarada em `src/40-Compatibilidade.cs`, com a prova acima.
- As consultas do acompanhamento leve usam o limite gratuito da DEX Screener, uma a cada 15 segundos no máximo. É a mesma cota que dá preço às posições. Por isso ele é o primeiro a parar: não consulta durante o limite da fonte (HTTP 429), nos dez minutos seguintes, nem enquanto houver posição aberta e a última leitura do monitor tiver falhado. Resta um caso: se a própria consulta dele for a que atinge o limite, a pausa vale para todos. A comparação de decisões usa entradas fixas e não mede esse efeito de rede.
- Registros antigos continuam legíveis. Campos novos ficam vazios neles. Estudos R2 não se somam aos R3.
- Para reverter, basta voltar ao programa anterior: os arquivos novos (`shadow-censo.json`, `rejeicoes.ndjson`) são ignorados por ele e as carteiras não mudam de formato.
