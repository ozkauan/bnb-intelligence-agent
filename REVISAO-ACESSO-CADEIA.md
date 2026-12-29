# RPC, horários, cotações e cobertura do Shadow

Frente C da rodada P0, 28/12/2026. PR independente sobre os contratos do PR 29. Nada foi publicado, instalado ou integrado à `main`, e nenhuma estratégia, stop, alvo, limite, perfil ou bloqueio mudou.

O repositório é público. Os exemplos abaixo são fictícios, e dos diagnósticos reais só aparecem conclusões.

## 1. Conclusão

- **O deslocamento de três horas era só do registro.** A coluna `bloco_utc` de `pool_reserve.csv` saía com a hora local do computador somada de novo. O motor sempre comparou o instante certo. O registro foi corrigido.
- **O código −32602 não quer dizer "tente de novo".** Os nós da BNB Chain usam o mesmo código para bloco que ainda não chegou, período que eles não guardam, resposta grande demais e pergunta errada. O agente repetia todos. Agora repete só o que pode passar.
- **O acesso experimental à cadeia está pronto e desligado.** Ele tem nós, cota, memória e pausas próprios, e não toca nos nós do agente.
- **A qualidade das cotações passou a ser medida sem nenhuma consulta a mais.**
- **Cada pool rejeitado agora aparece uma vez por dia, com o desfecho ou o motivo da falta.** Antes, quem não tinha vaga ou era interrompido sumia das contas, o que melhora a aparência dos rejeitados.
- **As decisões são iguais às da 526**: 84.076 linhas idênticas.

**O que não foi testado:** os nós reais. A rede deste ambiente não os alcança. Os limites deles vêm da documentação e das respostas gravadas em diagnósticos anteriores. O primeiro uso real precisa ser acompanhado.

## 2. Hipóteses

| Hipótese | Estado | Evidência | Correção ou decisão |
|---|---|---|---|
| `pool_reserve.csv` sai três horas adiantado no Brasil | Confirmado | A hora do bloco nascia sem fuso, e o registro a tratava como hora local | Hora nasce em UTC. Hora sem fuso é gravada como UTC. Testes `horarios fusos` e `horarios relogio` |
| O deslocamento afetava a confirmação de pool vazio ou a quarentena | Refutado | Ver a seção 3 | Nenhuma |
| −32602 é sempre temporário | Refutado | Quatro causas diferentes com o mesmo código | Causa lida no texto. Coluna `causa` em `rpc_issues` |
| O agente repetia consultas que voltariam recusadas | Confirmado | Três tentativas para "período fora do que o nó guarda" | Uma tentativa. Teste `rpc agente` |
| Um bloco ausente (−32001 ou resposta nula) dentro de um lote é aceito como leitura parcial, sem repetição | Confirmado, **correção pendente de autorização** | `rpc agente`, com o segundo nó atrasado | `StrictBlocks` existe e está desligado, sem opção na tela. Ligar muda a rapidez com que um pool vazio é provado, então muda a coorte |
| Nós respondem de alturas diferentes | Confirmado em simulação | `rpc leitura` | No acesso experimental, todas as perguntas de um pedido usam o mesmo bloco, conferido pelo hash antes e depois |
| Uma lista vazia de eventos prova que nada aconteceu | Refutado | Há nó que responde lista vazia para período que ele não guarda | Período antigo volta como "não oferecido", nunca como zero eventos |
| A fonte de cotações repete conteúdo | Confirmado antes, agora medido sempre | `rpc qualidade medidas` | Registro a cada cinco minutos em `qualidade_fontes.csv` |
| Os rejeitados sem acompanhamento fazem o resultado parecer melhor | Confirmado como lacuna da medição. O tamanho do efeito é **inconclusivo** | Os sem vaga não entravam em nenhum denominador | Seção 6. Precisa de dados novos |

## 3. RPC e o motor

**O que o motor recebe de diferente.** Só uma coisa. Quando o nó dá uma recusa que voltaria igual (período antigo, resposta grande, intervalo grande ou pergunta inválida), o motor recebe a mesma falha cerca de 1,4 s antes, porque não há mais duas esperas de 0,7 s. A leitura, a falha e a consequência são as mesmas.

**Nenhuma recusa temporária conhecida deixou de ser repetida.** O teste `rpc causas` passa 40 textos temporários conhecidos (geth, erigon, reth, nethermind, besu e serviços públicos) por seis códigos, e a decisão de repetir é igual à da 526 em todos. Quatro textos são ambíguos, porque um balanceador também os usa quando chega a um servidor atrasado: "missing trie node", "state not available", "invalid block range" e "request blocked". O agente continua repetindo os quatro.

**Quarentena, gravação e reabertura.** A prova da cadeia (`PoolProof`) não é gravada em arquivo: ao reabrir, o programa lê outra. Na memória, as comparações usam o instante e ignoram o fuso. O teste `horarios quarentena` percorre suspeita, quarentena com prova, reabertura, volta da liquidez e perda provada, no fuso de São Paulo e em outro, com a prova feita da forma antiga e da nova. As decisões e a carteira gravada são iguais. O mesmo cenário rodou sobre o código da 526, com saída idêntica. A comparação troca cada hora pela distância até agora, em quartos de hora, e ignora identificadores aleatórios e durações medidas em milissegundos.

## 4. Acesso experimental

Desligado por padrão, na opção **Acesso experimental à BNB Chain**. A sua cota é separada:

| Limite | Valor |
|---|---|
| Ritmo por nó | Começa em 15 perguntas por minuto, cai para 5 e sobe 5 por minuto sem problema, até 35 |
| Total por dia | 20.000 perguntas, contadas também depois de reabrir |
| Um limite recebido | Pausa de 5 minutos a 1 hora |
| Três falhas seguidas | Pausa de 1 minuto, que dobra até 30 minutos |
| Prioridades | Emergência, posição, normal e segundo plano. Cada uma deixa uma reserva para as de cima. Sem vaga para o pedido inteiro, nada é perguntado |
| Quando cede | O agente está confirmando um pool, ou há posição aberta com o monitor falhando ou a fonte limitada |

Três nós públicos sem chave, de operadores diferentes: `rpc-bsc.48.club`, `rpc-bsc.blockmachine.io` e `bsc.api.pocket.network`. Pela documentação, o segundo só responde eventos dos últimos 10.000 blocos sem chave, pouco mais de uma hora, e o programa usa 9.500. O terceiro aceita 500 blocos por pergunta. Histórico longo garantido e a origem do dinheiro das carteiras exigem uma conta, que não foi criada.

Cada resposta separa cinco tempos: hora original do bloco, hora do recebimento, hora ajustada pelo relógio dos servidores, latência e idade efetiva. Sem referência de relógio, a idade fica desconhecida, e não zero.

## 5. Qualidade das cotações

Mede só o que o programa já recebe: intervalo entre consultas, intervalo entre conteúdos novos, repetidas, fora de ordem, incompletas, congeladas, idade de cache quando o servidor informa, e divergência entre DEX Screener e GeckoTerminal com até 60 s de distância. Um sinal novo é a **liquidez parada**: o preço mudou três vezes ou mais em 90 s e a liquidez não.

Limites: a fonte não informa a hora do preço, então a idade é sempre mínima. O intervalo de renovação só aparece quando o programa consulta. As duas fontes não são provas independentes de execução.

## 6. Cobertura dos rejeitados

Cada pool conta uma vez a cada 24 horas e termina em um só desfecho: acompanhado por completo, em parte, perdeu a liquidez, sem cotação, interrompido ou sem acompanhamento. A soma sempre fecha com o total. Cada janela sem medida guarda o motivo: fonte falhou, fonte respondeu sem o par, cotação antiga, cedeu a vez, opção desligada ou programa fechado.

**Contra o viés de sobrevivência:**

- A cobertura usa todos os encerrados no denominador, inclusive os sem vaga.
- Com a opção **Cobertura ampliada do Shadow** ligada, 10% dos rejeitados fora da amostra são sorteados pelo endereço do pool e pelo dia. O sorteio só ocorre na primeira rejeição, então não depende do que o preço fez depois. São no máximo 60 ao mesmo tempo, com registro próprio (`rejeicoes_sorteio.csv`), fora do resumo das rejeições.
- Os sem acompanhamento que reaparecem em outras cotações são anotados como "vistos de passagem". É um mínimo, porque o programa deixa de ver quem sai do radar.

**Isolamento.** Quando a fonte limita o programa, ou o monitor falha com posição aberta, o Shadow para na hora e volta com 10, 20 e 30 contratos por vez, a cada dois minutos. Na 526 ele seguia com 30. Isso só reduz consultas.

Uma alta depois da rejeição não é lucro perdido, e nenhum preço do Shadow é usado como execução.

## 7. Testes e medidas

**Testes novos:** 19 grupos `rpc` e `horarios`, com dados fictícios e um servidor local. Levam cerca de um minuto. Cobrem nó fora do ar, resposta cortada, lixo, limite, nó atrasado, nós que discordam, relógio atrasado e adiantado em 190 s, cinco fusos, reinício, arquivo danificado, disco que recusa, falta de vaga, pausa e retomada.

**Quatro correções foram desfeitas de propósito,** e os testes acusaram cada uma: hora sem fuso, textos ambíguos, cota de pedidos grandes e gravação repetida.

| Verificação | Resultado |
|---|---|
| Suíte completa em Linux, antes dos dois últimos ajustes dos estudos | 175 grupos, 319.353 verificações, 0 falhas |
| Grupos tocados pelos dois ajustes, no código final | 70 grupos, 97.459 verificações, 0 falhas |
| Comparação de decisões com a 526 | 84.076 linhas idênticas |
| Suíte no Windows | No próprio PR |

**Dois defeitos meus, achados durante a revisão e corrigidos:**

- *Impasse na cota.* Um pedido grande de segundo plano gastava uma pergunta com o bloco mais novo e depois era recusado por falta de uma vaga, para sempre. Achado pela Frente B em simulação. Agora a vaga do pedido inteiro é conferida antes da primeira pergunta. Teste `rpc pedido inteiro`.
- *Gravação repetida.* Cada nova rejeição do mesmo token gravava uma linha, o que passaria do limite da pasta em um dia. Agora os contadores vão ao disco a cada meia hora e ao fechar, e o arquivo do dia é refeito quando chega a 16 MB.

| Consumo | Medida |
|---|---|
| Requisições com tudo desligado | Nenhuma a mais |
| Requisições com o acesso ligado | No máximo 35 perguntas por minuto em cada nó e 20.000 por dia, no total |
| Requisições com a cobertura ampliada ligada | No máximo uma consulta por minuto ao DEX Screener, só com sobra da cota, como no acompanhamento leve que já existia |
| Tempo por cotação medida | Cerca de 0,01 ms |
| Memória da qualidade, no limite de 3.000 pools | 3,3 MB |
| Memória dos rejeitados, no limite de 20.000 casos | 16 MB |
| Memória do acesso | No máximo 4.000 itens e 12 milhões de caracteres, cerca de 24 MB. É o teto do código, não uma medida |
| Disco | 48 MB no máximo na pasta `estudos-cadeia/acesso`. Os registros novos seguem o limite dos registros da sessão |
| Código | 69.962 bytes nos arquivos `121` a `124`. O arquivo único fica com 1.705.448 dos 2.097.152 bytes aceitos pelo atualizador |

## 8. Compatibilidade

- A parte `decisao` mudou de hash por causa de `13`, `14` e `15`. As duas provas estão em `src/40-Compatibilidade.cs`, uma a partir da 526 e outra a partir da 525, então a coorte e as 72 horas continuam.
- A parte `estudo` mudou, como em toda mudança do Shadow. As regras de classificação das rejeições continuam na R3.
- `pool_reserve.csv` e `rpc_issues.csv` ganharam colunas no fim. Nos arquivos antigos, só as linhas em que `bloco_utc` é maior que `data_utc` estão deslocadas.
- Voltar para a 526 não exige nada: ela ignora a pasta `estudos-cadeia/acesso`.
- `no_atraso_blocos_n` saiu da lista de nomes, porque o atraso é do nó, e não do token.

## 9. Pendências

1. Autorizar ou não `StrictBlocks`, com coorte nova.
2. Conferir os três nós reais com a opção ligada, começando por algumas horas.
3. Medir a cobertura em uma sessão nova antes de comparar rejeitados com comprados.
