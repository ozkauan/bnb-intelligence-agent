# Carteiras: bundles, insiders, snipers e criadores (rodada P0, frente B)

Data: 28/12/2026, com a rodada corretiva de 29/12/2026. Base: PR 29 (contratos da rodada P0), sobre a build 526. Publicada na 527, desligada por padrão.

**Resultado:** a infraestrutura está pronta, em observação e desligada por padrão. Nenhum número daqui compra, vende ou bloqueia. **Ela nunca consultou a rede real:** o ambiente de desenvolvimento não alcança os nós da BNB Chain. Tudo abaixo foi medido com dados sintéticos.

## O que foi feito

| Pedido | Como responde | Leituras |
|---|---|---|
| Primeiros compradores | Eventos `Transfer` desde a criação do token, ou desde a abertura do pool | `compradores_iniciais_n`, `compradores_iniciais_pct`, `compradores_novos_n`, `compradores_bloco_n` |
| Bundles | Grupos formados só por ligação forte: mesma transação com assinante conhecido, mesmo assinante, transferência direta, BNB enviado de uma para a outra, mesmo financiador comum | `bundle_grupos_n`, `bundle_pct`, `bundle_restante_pct`, `bundle_mesma_tx_n`, `bundle_valores_repetidos_n`, `vendas_coordenadas_n` |
| Insiders | Ligação demonstrada com o criador, direta ou por uma carteira no meio, ou recebimento antes da primeira compra | `insider_carteiras_n`, `insider_pct`, `insider_pre_lancamento_n`, `insider_pre_lancamento_pct` |
| Movimento durante a posição | O que entrou e saiu das carteiras ligadas desde a entrada, a cada 2 minutos | `ligadas_saida_pct`, `ligadas_vendas_n` |
| Snipers | Compras nos primeiros 10 segundos, sem o criador | `sniper_n`, `sniper_inicial_pct`, `sniper_restante_pct`, `sniper_pressao_x`, `sniper_recorrentes_n` |
| Criadores e financiadores | Memória por endereço, que continua entre sessões, com o destino dos tokens anteriores | `criador`, `criador_tokens_n`, `criador_colapsos_n`, `criador_esvaziados_n`, `criador_abandonos_n`, `financiador`, `financiador_tokens_n` |
| Concentração real | Pool, queima, contratos, roteadores, corretoras, bloqueadores e plataformas ficam separados das carteiras | `concentracao_real_pct`, `concentracao_grupos_pct`, `concentracao_contratos_pct`, `concentracao_queima_pct` |

Cada leitura leva fonte, bloco, hora em que foi conhecida, cobertura, confiança e limitação. O que não foi lido não tem número e diz o motivo.

**O que nunca junta carteiras:** comprar no mesmo bloco, pagar o mesmo valor, receber BNB de uma corretora, de um contrato ou de um endereço com 10.000 transações ou mais, e receber menos de 0,01% da oferta de alguém. Essas coincidências ficam anotadas como fracas.

Arquivos: `src/111` a `116` (113 KB) e `tests/CadeiaCarteiras.cs`. As opções são "Bundles, insiders e snipers" e "Criadores e financiadores", em Configurações. As duas precisam de "Acesso experimental à BNB Chain".

## Rodada corretiva de 29/12/2026

Resposta à revisão independente do ChatGPT sobre o commit `0fcc758`, na parte desta frente.

| Apontamento | Conclusão | Evidência no código revisado | Correção |
|---|---|---|---|
| `Fates` grava colapso antes do segundo operador | **Confirmado** | Uma leitura com um só operador, confiança média, gravava `Collapsed` na memória e no arquivo | Só `colapso_confirmado_utc`, que existe depois que dois operadores diferentes concordam, vira prova. A memória recusa qualquer outro caminho |
| `FateOf` mantém o pior desfecho mesmo se o segundo operador discordar | **Confirmado** | Depois da primeira resposta errada, "discordam", "não respondeu" e "negado" não mudavam mais nada | O provisório nunca entra, então não há o que desfazer. O que foi provado continua, mesmo se a liquidez voltar |
| `ReadingBoard.Get` combinado com `q.At` atribui a evidência a um instante anterior | **Confirmado** | O colapso levava a hora da cotação, que pode ser anterior à confirmação | O colapso leva a hora da própria confirmação. Os outros desfechos levam a hora em que o programa aprendeu, com a hora da cotação à parte |

Ao conferir esses três, apareceram outros defeitos do mesmo tipo, todos corrigidos:

1. **"Queda forte" contava como colapso.** É metade da liquidez ou menos e pode ser uma venda grande. Não entra mais.
2. **O que só a DEX Screener disse era somado ao que a cadeia confirmou.** `criador_colapsos_n` agora conta apenas colapsos com dois operadores. O resto está em `criador_esvaziados_n`. Se só há declaração da fonte, `criador_colapsos_n` fica desconhecida, porque zero seria um falso consolo.
3. **A hora era cortada no segundo ao gravar**, e depois de reabrir o fato parecia conhecido até um segundo antes. Agora é gravada inteira.
4. **O dossiê levava a hora do começo da leitura**, não a do fim, segundos ou minutos depois. Vale para as leituras gravadas e para os endereços da memória.
5. **A prova podia sair da memória por falta de espaço** depois de seis mudanças de desfecho. Agora saem as repetições.
6. **O colapso só era aprendido se chegasse outra cotação.** Um pool morto pode não ter outra. Agora a prova é procurada sem cotação.
7. **Mudança do relógio do computador** podia criar abandono ou esvaziamento falso. As esperas usam o contador da sessão. Relógio que volta para antes da entrada dava zero vendas das carteiras ligadas, e agora dá desconhecido.

**Instantes guardados em cada desfecho:** quando ficou conhecido, hora da cotação, hora do bloco lido, primeira evidência e número de operadores. O bloco lido mostra que a queda já tinha acontecido. Não é o bloco da retirada.

**Dados já gravados:** um colapso antigo sem o número de operadores volta a desconhecido ao abrir, sem apagar a linha e sem contar como dano. Leituras de dossiês das regras B1 não são restauradas. As regras agora são B2.

**Como foi testado:** o grupo novo "p0 carteiras colapso" cobre primeiro operador errado, segundo discordante, segundo sem resposta, impossibilidade de verificar, negação, queda forte, programa fechado entre as respostas, dois operadores concordantes, recuperação posterior e repetição depois de reabrir. No código revisado, 20 das 25 conferências desse cenário falham. No corrigido, todas passam.

**Dois testes antigos foram corrigidos porque descreviam o defeito:** um esperava colapso com uma leitura sem segundo operador, e outro esperava zero vendas com o relógio atrasado. O segundo agora exige "desconhecido". O primeiro deu lugar ao grupo novo, que é mais rigoroso.

**Pendente:** se o relógio do computador estiver muito adiantado na abertura, a memória esquece endereços vistos uma única vez, como se tivessem passado 30 dias. A cópia anterior do arquivo fica guardada. E um colapso confirmado enquanto este estudo está desligado só é aprendido se a leitura ainda estiver no quadro.

## Hipóteses

| Hipótese | Resultado | Evidência |
|---|---|---|
| Dá para reconhecer uma compra dividida entre carteiras só com nós gratuitos | **Confirmada em dados sintéticos** | Teste "p0 carteiras grupos" |
| Mesmo bloco ou mesma corretora bastam para ligar carteiras | **Refutada como regra.** Seis estranhos no mesmo bloco e quatro carteiras pagas pela mesma corretora dão zero grupos | "grupos" e "origem do BNB" |
| O nó gratuito mostra de onde veio o BNB | **Refutada.** Envio de BNB não gera evento. Exige um índice, com chave | Documentação da BNB Chain e da NodeReal |
| Os primeiros compradores podem ser lidos a qualquer momento | **Refutada.** Os nós sem chave guardam cerca de 9.500 blocos, uns 70 minutos | Limites publicados e frente C |
| Uma falha de RPC pode criar suspeita falsa | **Refutada em dados sintéticos.** Cada consulta falhou de sete maneiras: nenhuma criou grupo, insider ou sniper | "falhas" |
| A leitura cabe na cota gratuita | **Confirmada em nós simulados**, com o acesso da frente C | Tabela de medidas |
| Grupos, insiders ou snipers preveem prejuízo | **Inconclusiva.** Não há nenhum dado real ainda | Exige coleta em Shadow |
| Os limites escolhidos (10 s, 60 s, 10 blocos, 10.000 transações) são os melhores | **Inconclusiva.** São escolhas, não foram ajustados a resultado nenhum | |

## Defeitos encontrados e corrigidos durante o trabalho

1. **Impasse na cota.** Um pedido de fundo com 9 perguntas ou mais nunca era atendido pelo acesso da frente C, porque o bloco mais novo já gasta uma das 25. Foram 15 minutos de recusas no ensaio. As leituras passaram a lotes de até 8, e a frente C corrigiu o acesso (`fbbe302`).
2. **Venda depois da primeira leitura não contava** como coordenada quando as trocas do pool tinham sido lidas.
3. **Criador desconhecido contava como insider** dele mesmo. Agora a contagem fica desconhecida.
4. **"Zero grupos" sem nenhum assinante lido** virou desconhecido.
5. **Memória de endereços cheia** refazia a limpeza a cada endereço novo. O teste não terminava em 110 s e agora leva 6 s.

## Medidas (dados sintéticos, Linux com Mono)

| Item | Medida |
|---|---|
| Token novo, em segundo plano | 58 a 93 perguntas, 2 a 3 min e 20 s, com o acesso só para este estudo |
| Token com posição aberta | 39 a 137 perguntas, de imediato até 2 min e 20 s |
| Token antigo, só concentração | cerca de 34 perguntas |
| Acompanhamento | 8 a 9 perguntas, a cada 2 min por posição |
| Limite próprio | não começa token novo depois de 400 perguntas em uma hora. Posições continuam |
| Memória | 1,7 MB por dossiê de um token com 4.000 transferências, com até 8 dossiês |
| CPU | 71 ms por análise desse token, fora da janela. 5 µs por cotação ouvida |
| Disco | 11 KB por dossiê, com limite de 80 MB. Memória de endereços: até 11 MB |

As medidas de perguntas vieram de um ensaio com o código da frente C (`ba45f99`) e nós HTTP simulados. O resultado foi igual ao da cadeia falsa sem limite. Esse ensaio não faz parte deste PR, porque depende do código dela.

**Pior caso do acesso:** com outras frentes disputando a cota, a leitura demora mais. Depois de 15 minutos ela conclui com o que tem.

## Quando a coleta para no meio

| Parou antes de | Fica desconhecido |
|---|---|
| Criação do token ou transferências | Todas, menos o criador informado pela GoPlus e a memória dele |
| Assinantes das compras | `bundle_*`, menos `bundle_mesma_tx_n`; `vendas_coordenadas_n`; `compradores_novos_n` |
| Saldos finais | `bundle_restante_pct`, `insider_pct`, `sniper_restante_pct` e `sniper_pressao_x`, se houve transferências não lidas |
| Trocas do pool | Nada, mas as vendas avisam que um depósito de liquidez pode parecer venda |
| Origem do BNB (sempre, sem a chave) | `financiador`, `financiador_tokens_n` |

O reinício no meio de um dossiê descarta o que estava pela metade. O que já estava pronto volta com a hora original, sem nova consulta.

## O que falta para ativar a origem do BNB

O pedido e a leitura da resposta estão escritos e testados com respostas sintéticas. Faltam:

1. Autorização do Kauan e uma conta gratuita na NodeReal (MegaNode), com uma chave para a BNB Smart Chain. **Nenhuma conta foi criada.**
2. Um campo em Configurações que guarde a chave cifrada no Windows, fora do repositório, dos registros e da exportação.
3. No acesso da frente C, enviar `nr_getAssetTransfers` para `https://bsc-mainnet.nodereal.io/v1/{chave}`, com cota própria. Hoje ele responde "exige uma chave", sem consultar.

Pela documentação lida, o plano gratuito dá 10 milhões de unidades por mês, e cada pergunta custa 250. Um dossiê faz até 12, então cabem perto de 3.300 por mês. Isso não foi medido.

## Limites

- **Rede real nunca testada.** O primeiro uso deve ser em Shadow, olhando o relatório "Carteiras, criadores e grupos".
- Grupo, insider e sniper são hipóteses. Zero significa que nada foi encontrado, não que não exista.
- Os segundos são estimados por 0,45 s por bloco.
- Em segundo plano são lidos os assinantes de até 20 compras, e de até 60 com posição aberta. A cobertura mostra quanto.
- Token com mais de 12.000 transferências no intervalo fica com leitura parcial.
- Pools sem contrato próprio (V4 e Infinity) não têm a pressão dos snipers, porque o saldo do pool não é legível.
- A assinatura do evento de criação da Four.meme é pública, mas não foi publicada por ela, e não foi conferida na rede.
- A lista de corretoras tem só a Binance, de novembro de 2022, e parte dela mudou depois. O limite de 10.000 transações cobre o que a lista não tem.
- A memória só conhece o que este programa viu. "Colapso de liquidez" não diz quem a retirou, e não prova retirada de LP.
- Token antigo tem só a concentração, com as oito maiores carteiras da lista da GoPlus. O valor é um mínimo, e o máximo possível aparece junto.

## Testes

15 grupos "p0 carteiras": grupos e falsos positivos, origem do BNB, insiders, snipers e vendas, concentração, alcance do nó, falhas de RPC, cota, memória, criações, fila, janela, colapso, reinício e custo.

No Linux, a suíte completa passou sem falhas, e `--decisoes` deu as mesmas 84.076 linhas da 526. O hash de decisão continua `e40193a7311eaaef`. O resultado do Windows fica no PR.
