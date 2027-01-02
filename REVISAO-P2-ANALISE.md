# P2, frente D: análise pós-operação e relatórios

Atualizado em 01/01/2027, com os itens 2.5 e H do documento definitivo da P2. Não foi publicado nem instalado. A junção é da frente A.

## O que faz

O programa passa a guardar cada operação simulada das três redes, seguir o mercado por 24 h depois da venda e escrever o que aprendeu. Ele só escuta: nenhuma regra de compra, saída ou risco lê esses registros, e nenhuma conclusão muda uma regra sozinha.

| Pedido | Onde aparece |
|---|---|
| Motivo da entrada e da saída, resultado líquido, maior alta e maior queda | Redes, Análise, Operações |
| Comportamento depois da venda | Preço em 5, 15, 30, 60, 240 e 1.440 min |
| Saída que evitou prejuízo ou sacrificou lucro, entrada atrasada, custo que inviabilizou | Acertos e erros |
| Características de vencedoras e perdedoras, operações evitáveis | Acertos e erros |
| Rejeitadas que subiram | Rejeitadas |
| Relatórios de 1h, 6h, 12h, 24h e acumulado | Relatórios, e a pasta `pos-operacao/<rede>` |

## Documento definitivo: o que foi pedido e onde está

| Pedido (itens 2.5 e H) | Onde está | Teste (`p2 analise …`) | O que falta |
|---|---|---|---|
| Relatórios de 1h, 6h, 12h, 24h e acumulado, por rede e coorte | `src/273`, pasta `pos-operacao/<rede>` | `relatorios`, `periodos` | Dias de uso real |
| Separar conhecido, janela aberta, dado indisponível e cenário alternativo | `OutcomeState` em `src/276`, e em cada relatório, tela e tabela | `estados` | Nada |
| Não usar informação posterior para reescrever decisões | A compra e a recusa gravadas não mudam. O laudo só entra se já existia naquela hora | `estados`, `laudo` | Nada |
| Encontrados, recusados, motivos, elegíveis, compras e vendas | `PostFunnel` em `src/276` | `funil` | Nada |
| Custos estimados e simulados | `PostSections.Costs` em `src/277` | `liquidez` | Nada |
| Evolução de preço e liquidez, máximas e mínimas, desfechos | Registro e tabela por horizonte no acumulado | `registro`, `trilha`, `estados` | Nada |
| Rug pulls confirmados e suspeitos | `PostDrop` em `src/276` | `liquidez` | A intenção de quem tirou a liquidez não é comprovada por nenhum dado daqui |
| Criadores e carteiras relacionadas | Criador, parte do criador e das maiores carteiras, e criadores com mais de um token | `laudo`, `liquidez` | O criador vem da auditoria (frente C, `ce3cff7`). Na Ethereum é o que a GoPlus declara, sem confirmação na rede. Ligação entre carteiras diferentes não é registrada aqui |
| Qualidade e cobertura dos dados | Tempo observado, respostas por horizonte, sem cotação e o que ficou fora | `estados`, `periodos` | Nada |
| Separar rede, coorte, versão, estratégia e origem | Um arquivo por rede. Build, estratégia e origem em cada linha | `aprendizado`, `funil` | Nada |
| Comparações futuras entre mercados | Relatório "Comparação entre redes", sem total | `comparacao` | Amostra: a tela diz quanto falta |
| Modelos por rede, só em Shadow e sem amostra insuficiente | `aprendizado-<rede>.csv` na exportação, e o aviso do que falta. Nada é treinado | `aprendizado` | Amostra |
| 5 GB e projeção diária e mensal das três redes | `src/278`, relatório "Armazenamento" | `espaco` | Medida com as três redes ligadas |

**Parcial sem contar duas vezes.** O teste `p2 analise conciliacao` usa valores inventados: compra de US$ 5,00, parcial de US$ 3,10 e final de US$ 4,20 dão +US$ 2,30, uma vez só, na hora em que a operação fecha.

**As duas carteiras da Ethereum.** O controle de US$ 5 em Shadow não entra neste registro. A carteira antiga e a nova têm coortes diferentes e não são somadas.

## Pool vazio, suspeita e queda

- **Comprovado:** a rede foi lida e o pool não tinha nada. Na BNB, o motor exige dois nós. É um fato do pool, não uma prova de golpe.
- **Suspeita:** em duas cotações seguidas a liquidez ficou em 10% ou menos da inicial, abaixo da metade do que a queda do preço explicaria em um pool comum. É hipótese.
- **Queda sem sinal de retirada:** o preço caiu 90% ou mais, e a liquidez acompanhou.
- Venda impossível por bloqueio do contrato não é contada como pool vazio.

## Armazenamento

O limite de 5 GB valia só para os registros detalhados. Com ele em 2 GB ou mais, depois da primeira medida, os registros detalhados passam a ficar com o que sobra do limite depois das outras pastas, e nunca com menos da metade. O limite de fábrica, de 1 GB, continua igual. Nada é apagado por isso: ao chegar ao limite, o registro detalhado para, como já acontecia. Se as outras pastas passarem de metade do limite, o total pode passar dos 5 GB, e o relatório mostra isso.

O programa mede a pasta 10 minutos depois de abrir e a cada hora. O ritmo só aparece com 3 h observadas.

| Rede | Por dia, 24 h ligado | Em 30 dias | Base |
|---|---|---|---|
| BNB Chain, com os registros comuns | Cerca de 50 MB | Cerca de 1,5 GB | Estimativa pelo volume de uma sessão real da versão 529, já compactado |
| Solana, só a observação da 529 | Cerca de 10 MB | No máximo 60 MB | Estimativa pelo mesmo diagnóstico. Ela para no próprio limite |
| Solana, com scanner, auditoria e análise | Sem medida | No máximo 213 MB, mais o livro da carteira | Soma dos limites de cada estudo |
| Ethereum, conjunto completo | Sem medida | No máximo 213 MB, mais o livro da carteira | Soma dos limites de cada estudo |

Nesse ritmo os 5 GB durariam perto de 80 dias. O teste de seis horas com as três redes ligadas já mostra o número medido no relatório "Armazenamento".

## Achados desta etapa

| Achado | Situação | Impacto | Mudança e teste |
|---|---|---|---|
| "Sem resposta" juntava o que ainda ia ser respondido com o que nunca seria | Confirmado, corrigido | O leitor não sabia se faltava esperar ou se o dado não existia | Dois estados separados. `estados` |
| O limite de 5 GB não cobria a pasta inteira | Confirmado, corrigido | O total podia passar do escolhido | `src/278`. `espaco` |
| Recusas sem preço ou sem vaga não apareciam em nenhuma contagem por motivo | Confirmado, corrigido | O funil parecia menor do que era | Contagem antes da vaga. `funil` |
| As quedas observadas na Solana (mediana de −19,43% em 30 min e −72,30% em 4 h) mostram que vender antes é melhor | Inconclusivo | São retornos brutos de projetos anunciados, não das operações | Nenhuma regra mudou. O acumulado mostra a mesma medida para o que o programa vendeu ou recusou |

## Código e opções

Código em `src/270` a `src/278`, testes em `tests/PosOperacao.cs` e `tests/PosOperacaoRelatorios.cs`. A opção `pos_operacao` nasce ligada e não consulta nada. A `depois_da_venda` nasce desligada, porque consulta a rede, e liga junto com as redes no botão da tela Redes. As duas ficam em Configurações. A segunda consulta o DEX Screener só para os mercados da BNB já vendidos ou recusados, no máximo 12 pedidos por minuto, pela cota dos estudos.

## Como cada conclusão é tirada

- **Saída.** Compara o resultado com o que daria vender 1 h depois, com os mesmos custos e a liquidez daquela hora. Só há veredito se a diferença passar de 10% do valor investido. É uma estimativa: ninguém sabe se aquela venda seria possível.
- **Entrada atrasada.** O preço andou 5% ou mais entre a decisão e a compra. O efeito é dado em pontos do valor investido.
- **Custo inviabilizou.** O preço deu ganho e os custos viraram prejuízo. Se falta uma parte do custo, fica desconhecido.
- **Evitáveis.** Só vale aviso que já existia na hora da compra, e a tabela mostra também os ganhos que tinham o mesmo aviso.
- **Características.** Exige 10 vencedoras e 10 perdedoras independentes (contratos do mesmo criador valem um voto), teste exato de Fisher e correção de Holm. Passar no teste é sinal nesta amostra, não prova.
- **Rejeitadas.** Subiu quem pagaria os custos e renderia 20%, com liquidez para vender. A alta de um contrato recusado por segurança ou sem auditoria aprovada é contada à parte e nunca vira oportunidade perdida.
- **Coortes e redes.** Nunca são somadas. Compras manuais e operações anteriores a este registro têm coortes próprias.

## Defeitos achados durante a entrega

Todos eram deste código novo. Nenhum chegou a uma versão publicada.

| Defeito | Situação | Causa e impacto | Correção e teste |
|---|---|---|---|
| O depósito da Solana variava com o preço | Confirmado, corrigido | O valor devolvido ao fechar a conta do token entrava na conta de "e se tivesse mantido" e distorcia o veredito da saída | O depósito fica fixo. `p2 analise ciclo` |
| Mudança de horário criava período vazio ou ainda não terminado | Confirmado, corrigido | A hora que não existe e a hora repetida. O Brasil não tem horário de verão hoje, mas o relógio do computador pode ter outro fuso | `p2 analise periodos` |
| "Maior queda +7%" em quem nunca caiu abaixo da compra | Confirmado, corrigido | Só texto | Agora diz "nenhuma". `p2 analise conclusoes` |

## O que foi testado

- Os 21 grupos `p2 analise`, só com dados fictícios, passam no Mono. Entre eles: reabrir depois de uma queda sem perder operação, linha cortada, arquivo preso por outro programa, limite de disco, mercado que esvazia, cotação dez vezes errada e puro acaso (no máximo 6 sinais falsos em 60 amostras).
- `p2 analise ciclo` usa o ciclo de verdade da Solana e da Ethereum, já com a carteira de US$ 1.500, e mercados fictícios. O resultado do registro é igual ao da carteira.
- `p2 analise bnb` e `p2 analise janela` fazem o mesmo com o motor da BNB, e conferem que nenhum pedido sai pelas fontes do agente.
- Juntos com a integração em `bffe799`: todos os grupos `p2` (9.706 verificações), `interface` e `p0 contrato` (24.274), sem falha.
- `--decisoes`: as 84.076 linhas são idênticas às da versão 529. Medido com a integração em `ff3cd90`, antes da última junção.
- Uma falha vista e não explicada: `p1.1 integridade lab46 pico` falhou uma vez, com três suítes rodando ao mesmo tempo. Sozinho e com o grupo inteiro passou, nesta versão e na anterior. O teste não usa este código. A causa não foi comprovada.
- As telas Rejeitadas e Relatórios foram conferidas em imagem a 1440.

| Origem do dado | Uso nesta frente |
|---|---|
| Fictício | Todos os testes |
| Histórico real | Só os volumes de disco da tabela de armazenamento, medidos fora do repositório |
| Rede real | Nenhum. O teste de seis horas é do conjunto |

**Não testado nesta frente:** Windows, suíte completa, rede real e o computador do Kauan.

## Limites

- O programa fechado não vê o mercado. O horizonte sem cotação fica "sem cotação", e o relatório diz quanto do período foi observado. Ao reabrir, só saem os relatórios das últimas 24 h.
- Na BNB, o preço de descoberta é a primeira cotação que esta sessão viu, e o de decisão é aquele em que a observação começou.
- Mercado que sai do DEX Screener fica desconhecido. Pool vazio visto por cotação é suspeita, não prova.
- A suspeita de retirada supõe um pool comum. Em pools de liquidez concentrada ela pode errar para os dois lados.
- "Encontrados" conta cada token uma vez por dia UTC. Um período que cruza a meia-noite UTC pode contar o mesmo token duas vezes.
- Um relatório feito com atraso, porque o programa estava fechado, mostra o depois da venda como era conhecido quando foi escrito. As contagens do período não mudam.
- Os registros comuns do programa contam na BNB, porque quase todos vêm do motor dela.
- Cada rede segue até 1.200 recusas ao mesmo tempo, no máximo 300 delas sem auditoria aprovada. O que passa disso é contado como "recusas sem vaga".
- Cada rede tem 33 MB. No limite saem os dias mais antigos de cotações, com pelo menos dois dias mantidos. Operações nunca são apagadas, então, com muitas delas, a pasta pode passar um pouco disso.
- Com poucas operações, os relatórios dizem que a amostra é pequena. Eles não provam rentabilidade.
