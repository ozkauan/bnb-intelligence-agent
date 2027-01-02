# Auditoria de segurança de Solana e Ethereum

Rodada P2, frentes C e D. Regras S1 em 31/12/2026, S2 em 01/01/2027. Decide se um token pode ser comprado na simulação. **Sem merge, publicação ou número de build.** A BNB Chain continua com a auditoria do motor V7.4, sem nenhuma mudança.

## 1. Conclusão

- **Cada rede tem a sua auditoria.** A Solana passa por 12 verificações e a Ethereum por 16. Nas duas, uma linha a mais aparece quando algo mudou depois da primeira leitura. Uma reprovação recusa, uma dúvida espera, e só tudo provado aprova.
- **Dado que falta nunca aprova.** Tirando uma consulta de cada vez, em cada rede e formato, nenhuma auditoria aprovou. A única exceção é a Honeypot.is, que é uma segunda opinião também na BNB.
- **Os limites da BNB foram mantidos ou endurecidos:** imposto até 5%, dez maiores até 45%, criador até 10%, e a mesma função que olha o padrão das compras.
- **A auditoria leu tokens reais nas duas redes.** Na Solana, aprovou parte da amostra. Na Ethereum, nenhum token real foi aprovado até agora.
- **Na Ethereum haverá poucas compras.** Só tokens com até cerca de 33 horas podem ser provados com fontes gratuitas.
- **Indicadores experimentais nunca decidem.** Criador, financiadores, primeiros compradores e volume repetido são estudados à parte, com a sobra da cota.
- **Aprovado não quer dizer seguro.** Nenhum resultado aqui mede quantos golpes a auditoria evita.

## 2. O que é verificado

| Verificação | Solana | Ethereum | Limite |
|---|---|---|---|
| Formato do mercado | PumpSwap, lido na conta do pool | Uniswap V2, V3 e V4, confirmados pelos contratos da Uniswap | V4 com programa próprio (hook) não passa |
| Poder de criar unidades | Lido na cadeia | GoPlus | Nenhum |
| Congelar, pausar, bloquear carteiras | Cadeia, com as extensões do Token-2022 | Cadeia e GoPlus | Nenhum. Função desconhecida espera |
| Código trocável | Não se aplica | Cadeia e GoPlus | Recusa. Código não publicado também |
| Imposto | Extensão do token | GoPlus, só depois de ela medir este mercado, ou Honeypot.is | 5%. Vale o maior |
| Taxa do mercado | Fica com o custo da operação | Lida no mercado | 5% por troca |
| Liquidez presa | Recibos destruídos | V2: destruídos ou em contrato de trava. V3 e V4: dono de cada posição | 95% |
| Dez maiores carteiras | Lista completa de donos | Lista completa, refeita pelos eventos e conferida no contrato | 45%, com ao menos dez carteiras |
| Saldo do criador | Lista completa | Contrato e GoPlus. Diferença acima de 2 pontos espera | 10% |
| Carteiras com saldo igual | Sim | Sim | Oito ou mais, com 10% da oferta |
| Compras coordenadas | Transações do pool no mesmo bloco | Mesma função da BNB | Oito no mesmo bloco e metade da amostra |
| Venda | Venda vista na cotação | Venda vista, GoPlus e venda simulada quando há | Sem venda vista, espera |
| Quem pode operar e quanto | Extensões do Token-2022 | GoPlus: compra bloqueada, espera entre operações, lista ou limite que o dono muda. Limite fixo lido no contrato | Recusa. O limite fixo vai ao ciclo em tokens, e o ciclo confere se a entrada cabe |
| Histórico do criador | Só indicador | GoPlus: honeypot do mesmo criador | Recusa |
| Mudança depois da primeira leitura | Oferta que cresceu, imposto que subiu | Os mesmos, mais código trocado e contrato que voltou a ter dono | Recusa. Em posição aberta, avisa, menos no imposto |
| Segunda fonte | GoPlus | GoPlus | Discordância recusa ou espera |

**Alerta em posição aberta** só sai de um fato lido, nunca de uma fonte que falhou. Pausa, token não transferível e venda simulada que falha marcam a posição como sem valor. Os outros alertas fazem vender pelo preço.

**Natureza de cada resposta**, na tela e no arquivo:

| Natureza | Quando |
|---|---|
| Comprovada | Lida na cadeia, com o bloco |
| Declarada | Dita pela GoPlus, pela Honeypot.is ou pela cotação |
| Inferida | Conclusão sobre fatos da cadeia: saldos iguais, mesmo bloco e padrão das compras. Já recusavam na S1 e continuam, porque tirar seria afrouxar |
| Experimental | Indicador em estudo. Não aprova nem recusa |
| Desconhecida | Não foi lida. Impede a compra |

## 3. Requisitos do documento da P2

Os testes são grupos `p2 seguranca ...`. "S1" é o que já estava entregue em 31/12.

### Solana

| Requisito | Onde | Teste | O que falta |
|---|---|---|---|
| Emissão, congelamento, SPL e Token-2022, taxas, hooks, delegado, restrições | S1, `src/281` | `solana` | Nada |
| Concentração de holders | S1, lista completa | `solana donos` | Mais de uns 14 mil registros espera |
| Distribuição inicial | Indicadores do lançamento, `src/285` | `indicadores solana` | Só curva com até 5.000 transações |
| Carteiras relacionadas e financiadores comuns | `financiador`, `financiador_comum_n` | `indicadores solana` | Só criador e cinco maiores, com menos de 1.000 transações |
| Bundles, insiders e snipers | `bundle_*`, `insider_carteiras_n`, `sniper_*` | `indicadores solana` | Só as 20 primeiras transações |
| Histórico do criador | `criador_tokens_n`, `criador_migrados_n`, `criador_mercados_fracos_n` | `indicadores solana` | Outra carteira da mesma pessoa não aparece |
| Liquidez e retirada | S1, e de novo em cada reauditoria da posição | `solana`, `posicao` | Nada |
| Migração da curva | `migracao_curva` | `indicadores solana` | Diz a origem, não a qualidade |
| Venda possível | S1: regras do token e venda vista | `solana` | Não há venda simulada gratuita |
| Manipulação de volume | S1 (mesmo bloco), e `participantes_*`, `volume_mesmas_carteiras_pct` | `solana`, `indicadores solana` | Várias carteiras de uma pessoa não aparecem |
| Mudanças suspeitas | `mudou` | `mudou depois` | A comparação recomeça ao reabrir o programa |

### Ethereum

| Requisito | Onde | Teste | O que falta |
|---|---|---|---|
| Honeypot, impostos, impostos alteráveis, emissão, blacklist, poderes, código trocável | S1, `src/282` | `ethereum` | Depende da GoPlus |
| Whitelist, restrição por carteira e limite por transação | `limites` | `limites e historico` | Limite com nome incomum espera |
| Concentração, liquidez e donos das posições | S1 | `ethereum donos`, `ethereum liquidez` | Só até 33 horas |
| V2, V3 e V4 separados | S1. A conta de reservas só existe na V2. V3 e V4 somam posições | `ethereum liquidez` | V4 com hook não passa |
| Renúncia ou trava não bastam | S1. Cada uma é só uma das 16 verificações | `ethereum` | Nada |
| Histórico do criador | `historico`, `criador_transacoes_n`, `criador_contratos_maliciosos_n` | `limites e historico`, `indicadores ethereum` | A GoPlus só conhece o que já marcou |
| Carteiras relacionadas, bundles e insiders | O estudo de carteiras da BNB, no ritmo de 12 s por bloco | `indicadores ethereum` | Nenhuma fonte gratuita diz a origem do ETH. Fica como não consultado |
| Mudança depois da abertura | `mudou` | `mudou depois` | Recomeça ao reabrir |

**Contagem por filtro.** O relatório e o arquivo `filtros.csv` da exportação mostram quantos ativos diferentes chegaram a cada verificação, passaram, reprovaram ou ficaram sem prova, por rede e por versão das regras. Não leva endereço. Teste: `natureza e filtros`.

## 4. Hipóteses e defeitos

| Item | Situação | Evidência | Causa, impacto e decisão |
|---|---|---|---|
| O imposto zero da GoPlus prova que não há imposto | **Refutado** | Tokens reais novos traziam 0 com `is_in_dex` igual a 0 | Ela responde zero antes de medir. Só vale quando este mercado está na lista dela |
| A lista de donos da GoPlus está em dia | **Refutado** em tokens novos | Um token em que ela dava 100% ao criador e uma só carteira, já com dezenas de donos na cadeia | A lista passou a vir da cadeia. Discordância espera |
| O nó público da Solana entrega as maiores carteiras | **Refutado** | `getTokenLargestAccounts` recusado em 5 de 5 | Lida a lista completa, com a soma conferida contra a oferta |
| Liquidez de V3 e V4 pode ser provada de graça | **Confirmado, com limite** | Posições reais lidas, com dono e faixa de preço | Quase sempre o dono é uma carteira comum, que pode retirar tudo. Recusa |
| Taxa do mercado não esconde risco | **Refutado** | Mercados V4 reais com taxas de 90% a 99,99% | Taxa acima de 5% recusa |
| Uma carteira com delegação (EIP-7702) parece um contrato | **Confirmado** como risco, tratado | Teste `p2 seguranca ethereum liquidez` | Conta como carteira |
| A S1 deixava passar limite, lista e espera que o dono controla | **Confirmado** | Os campos da GoPlus não eram lidos | Corrigido na S2. Teste `limites e historico` |
| Vários `getTransaction` em um pedido cabem na cota da Solana | **Refutado** | Cinco em um pedido foram recusados. Um por pedido também foi recusado depois de uns 10 a 20 seguidos, a cada 6 ou 20 s, em quatro de cinco tentativas com um só nó | Um por pedido, a cada 20 s, e o nó seguinte assume quando um recusa. Com essa troca, um token real fechou 40 consultas, com 3 recusas e nenhuma pausa. Se todos recusarem, os indicadores param 30 min e continuam do mesmo ponto, até três vezes |
| Uma compra da Ethereum passa naturalmente | **Não observado** | Seção 6 | Os filtros não foram afrouxados |
| A auditoria melhora o resultado | **Inconclusivo** | Falta amostra de operações | Precisa de uso real |

## 5. Premissas novas

Foram escolhidas antes de qualquer operação e não foram validadas: **95% da liquidez presa**, **oito carteiras com saldo até 2% diferente somando 10%**, **taxa do mercado até 5%** e **trava com mais de 24 horas pela frente**. A S2 acrescenta: **imposto que sobe 1 ponto** desde a primeira leitura recusa. Todas só endurecem a regra. Mudar qualquer uma abre outra coorte.

## 6. Rede real, fora da suíte

| Amostra | Resultado |
|---|---|
| Solana, 7 mercados, com vendas supostas por nós | 5 aprovados, 1 recusado (62 de 62 transações no mesmo bloco), 1 sem prova do criador |
| Solana, 8 mercados novos, com vendas reais da cotação | 6 aprovados, 1 sem prova do criador, 1 ainda sem análise da GoPlus |
| Ethereum, 11 mercados V2, V3 e V4 | Nenhum aprovado: 7 recusados e 4 sem prova |

| S2, Solana, 8 mercados em 01/01 | 6 aprovados, 1 recusado (67 de 67 transações no mesmo bloco), 1 sem prova do criador |
| S2, Ethereum, 17 mercados em 01/01 | Nenhum aprovado: 11 recusados e 6 sem prova |

**Onde os 17 da Ethereum pararam** (01/01/2027, 15h45 UTC):

| Verificação | Chegaram | Passaram | Reprovaram | Sem prova | Causa |
|---|---|---|---|---|---|
| Formato | 17 | 11 | 0 | 6 | 5 V4 criados fora do contrato de posições e 1 com hook |
| Poderes do dono | 11 | 8 | 3 | 0 | Pausar, mudar imposto ou saldos, criar unidades |
| Venda | 11 | 7 | 0 | 4 | A GoPlus ainda não tinha medido |
| Limites | 11 | 10 | 0 | 1 | Limite com nome desconhecido |
| Histórico do criador | 11 | 9 | 0 | 2 | Campo ausente |
| Imposto | 11 | 10 | 0 | 1 | Mercado ainda não medido |
| Liquidez presa | 8 | 0 | 8 | 0 | O dono podia retirar tudo |
| Vendas recentes | 17 | 1 | 0 | 16 | Nenhuma venda nos 5 minutos da cotação |
| Carteiras, criador, saldos iguais, compras | 0 | 0 | 0 | 0 | A liquidez reprovou antes |

Contrato, código trocável, pausa e taxa passaram em todos os que chegaram. **O filtro decisivo foi a liquidez solta: os oito que chegaram a ele reprovaram.** É um fato lido na cadeia, e não há motivo para afrouxar.

Cada auditoria usou 5 consultas na Solana e de 2 a 9 na Ethereum. Amostra pequena e escolhida entre tokens em destaque: não representa a rede.

## 7. Limites

1. **Ethereum só até cerca de 33 horas.** O nó gratuito entrega 9.900 blocos de eventos. Token mais antigo fica em espera.
2. **Depende de um nó que entregue 9.900 blocos de eventos** na Ethereum e de `getProgramAccounts` na Solana. Sem eles, o token espera.
3. **A Honeypot.is não foi testada na Ethereum real:** este ambiente não alcança o site. O formato é o que o motor já usa na BNB.
4. **Contratos de trava dependem da GoPlus** para o nome e o prazo. A cadeia confirma só o saldo. Nenhum caso real foi visto.
5. **Donos com mais de uns 14 mil registros** não cabem em uma resposta na Solana. O token espera.
6. **Não detecta** o mesmo dono em carteiras com saldos diferentes, nem venda em massa futura.
7. **Saldo guardado dentro do contrato central do V4** é tratado como do mercado.
8. **Os indicadores não foram comparados com o que aconteceu depois.** Nenhum tem precisão medida. Os do lançamento na Solana nunca foram vistos em um token real.
9. **A S2 abre outra coorte.** Os laudos da S1 são contados à parte.

## 8. Testes

17 grupos `p2 seguranca`, com 7.811 verificações: cada critério passando, reprovando e sem dado, consulta a consulta, respostas estragadas ao acaso, fontes que caem, memória, disco, tela, limites, mudanças, filtros e indicadores. `--decisoes` é idêntico ao da build 529. O resultado da suíte no Windows está no PR.
