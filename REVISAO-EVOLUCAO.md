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
- **Melhorou ou Piorou:** exige, de cada lado, 20 contratos diferentes, 72 horas observadas com os serviços funcionando e operações em 3 dias, com o intervalo da diferença fora do zero (95% na medida principal, 99% nas demais), e que a conclusão resista à retirada de um único contrato.
- **Comparação incompatível:** valor por entrada, parâmetros, motor ou estratégias diferentes.
- **Tempo observado:** o calendário entre a primeira e a última operação não conta. Uma versão sem tempo registrado fica em "Dados insuficientes". A tela mostra tempo válido, tempo aberto, parte do período observada e interrupções.
- **Sem diferença conclusiva por condição diferente:** mistura de estratégias, exposição acima do dobro, mercado diferente (medido pelos tokens rejeitados), mais de 10% de resultados faltando, parâmetros não registrados ou misturados, serviços funcionando em menos de 80% do tempo aberto, horários do dia com menos de metade em comum ou mais da metade dos contratos em um único dia.
- **Só descritivo:** PnL total, drawdown, frequência e exposição dependem do tempo de uso e não recebem julgamento.

## 3. Relatório de evolução

Aparece na mesma tela, em `evolucao.txt` e `evolucao.csv` no diagnóstico exportado, e resumido nos relatórios automáticos. Traz o que mudou, o que melhorou e piorou, problemas que persistem, filtros a investigar, hipóteses sem dados, amostras e limitações. Só aponta hipóteses.

## 4. Tamanho da entrada

Laboratório, Tamanho da entrada. Refaz os custos das posições encerradas para US$ 5, 10, 15, 25 e 50, com os mesmos preços. Usa só a coorte ativa e a carteira exibida; se elas não têm dados, diz isso e informa quantas posições de outras coortes ficaram de fora. Exige 60 contratos, operações em 7 dias diferentes, 168 horas observadas com os serviços funcionando em 80% do tempo aberto, resultado positivo comprovado, duas metades positivas, liquidez registrada em 90% das posições, saída com impacto de até 2% em 95% delas, drawdown projetado dentro do limite e exposição que caiba no limite atual. O valor de US$ 5 não é alterado e nada entra no PnL. O laboratório do PR 16 responde outra pergunta, com replay de saídas diferentes, e não foi incorporado.

## 5. Testes

- Suíte completa no Linux, na rodada corretiva: 297.392 verificações, nenhuma falha. O resultado do Windows está na descrição do PR 18.
- Decisões contra a build 525: 12.000 tokens fictícios em 4 carteiras e 1.954 operações, 84.076 linhas idênticas.
- Dez grupos novos (`evolucao` e `rejeicoes` da cota): computador desligado entre operações, versões parcialmente observadas, parâmetros misturados, 429 do próprio estudo, posições parciais entre builds, posições abertas na atualização, registros ausentes e repetidos, PnL e patrimônio conferidos com o livro, Shadow separado, leituras e tamanho da entrada.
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
- O acompanhamento leve, que faz consultas a mais na DEX Screener, fica desligado por padrão (seção 8). Os estudos completos do Shadow já existiam na build 525 e continuam com o mesmo volume de consultas.
- Registros antigos continuam legíveis. Campos novos ficam vazios neles. Estudos R2 não se somam aos R3.
- Para reverter, basta voltar ao programa anterior: os arquivos novos (`shadow-censo.json`, `rejeicoes.ndjson`) são ignorados por ele e as carteiras não mudam de formato.

## 8. Rodada corretiva: itens 4, 5 e 6

| Apontamento | Resultado | O que mudou |
|---|---|---|
| 4. O estudo pode consumir a cota das posições | Confirmado. Um HTTP 429 causado pelo estudo iniciava a pausa comum e deixava as posições sem preço; o teste "rejeicoes isolamento" reproduz o caminho antigo | Desligado por padrão, com chave em Laboratório, Filtros. Cota própria, conexão própria e pausa própria |
| 5. O indicador de tamanho pode usar outra coorte | Confirmado. Escolhia a última coorte com posições encerradas | Só a coorte ativa. Os sete dias passaram a ser tempo observado |
| 6. O calendário não prova três dias observados | Confirmado. Também havia só um aviso, e não um impedimento, com parâmetros desconhecidos ou misturados | 72 horas válidas por lado e os impedimentos listados na seção 2 |

**Cota do estudo.** A DEX Screener não informa quanto resta. O programa supõe 60 consultas por minuto, o menor limite que a documentação oficial cita, e reserva 24 para as posições, mais 24 a cada 30 contratos monitorados. O estudo só consulta quando o último minuto medido deixa essa reserva intacta, no máximo uma vez por minuto. Ele também cede quando o monitor está consultando ou quando a fonte falhou nos últimos dez minutos. O primeiro 429 dele o para por uma hora, e o segundo até o programa reabrir.

**Prova.** Em 40 simulações de três horas, contra uma fonte que recusa a consulta 61 de cada minuto, o estudo fez 3.042 consultas e nenhuma foi recusada. O programa teve 1.041 recusas sem o estudo e as mesmas 1.041 com ele. Com um 429 real no servidor de teste, a consulta seguinte da posição trouxe preço.

**Limite da prova.** É simulação. O limite real da fonte e outros programas no mesmo endereço de internet não são conhecidos. Por isso as consultas a mais continuam desligadas por padrão.

## 9. Segunda auditoria: de quem é cada rejeição

**Confirmado.** Nas comparações por coorte e por estratégia, valia só o horário da rejeição. Em um teste com parâmetros A, B e A de novo, a coorte A recebia 90 rejeições, 30 delas de B, com 30 oportunidades perdidas que não eram dela. Nenhuma das quatro comparações separava as carteiras. A build gravada era a do fim do estudo, duas horas depois da rejeição.

**Correção.** Build, motor, parâmetros, coorte, carteira e estratégia são gravados no momento da rejeição e não mudam depois.

| Indicador | Regra |
|---|---|
| Rejeitados e oportunidades perdidas | Só entram rejeições desta carteira, com a build, o motor, a coorte ou a estratégia do grupo comprovados pelo registro |
| Rejeições sem atribuição | Contadas à parte. Não entram em nenhum resultado |
| Variação dos rejeitados nestas condições | Mesma build, motor ou coorte, em todas as carteiras. Por estratégia não existe, porque estratégias simultâneas veem o mesmo mercado |
| Referência geral do período | Todas as rejeições do intervalo, identificada como referência que não é resultado do grupo |

- **Critérios de comparação:** a diferença de mercado impede a conclusão quando cada lado tem a própria amostra. Sem ela, a referência geral só é usada entre períodos separados, com o aviso de que não pertence a nenhum lado. Em períodos sobrepostos ela contém as mesmas rejeições dos dois lados, então vira apenas uma nota.
- **Carteiras que dividem um estudo:** a segunda carteira só recebe a rejeição se as condições eram as mesmas do início do estudo. Se não eram, fica sem atribuição.
- **Parâmetro recém-trocado:** até o histórico permanente registrar a troca, a coorte fica desconhecida.
- **Registros antigos:** sem esses campos, servem só como referência geral, exceto pelo motor na variação dos rejeitados, que já era gravado na rejeição.
- **Limite:** sem setup reconhecido no token, a estratégia fica desconhecida. É o caso de toda rejeição por falta de setup.

**Prova.** O teste "evolucao atribuicao" cobre coortes intercaladas, estratégias simultâneas, carteiras, motores, registros antigos, troca de parâmetro com o programa aberto e a releitura do estudo salvo. Com a regra antiga de volta, ele falha. As decisões continuam idênticas às da build 525 em 84.076 linhas e 1.954 operações fictícias.
