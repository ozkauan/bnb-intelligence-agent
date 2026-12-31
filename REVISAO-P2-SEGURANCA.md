# Auditoria de segurança de Solana e Ethereum

Rodada P2, frente C, 31/12/2026. Decide se um token pode ser comprado na simulação. **Sem merge, publicação ou número de build.** A BNB Chain continua com a auditoria do motor V7.4, sem nenhuma mudança.

## 1. Conclusão

- **Cada rede tem a sua auditoria.** A Solana passa por 12 verificações e a Ethereum por 14. Uma reprovação recusa, uma dúvida espera, e só tudo provado aprova.
- **Dado que falta nunca aprova.** Tirando uma consulta de cada vez, em cada rede e formato, nenhuma auditoria aprovou. A única exceção é a Honeypot.is, que é uma segunda opinião também na BNB.
- **Os limites da BNB foram mantidos ou endurecidos:** imposto até 5%, dez maiores até 45%, criador até 10%, e a mesma função que olha o padrão das compras.
- **A auditoria leu tokens reais nas duas redes.** Na Solana, aprovou parte da amostra. Na Ethereum, nenhum token real foi aprovado até agora.
- **Na Ethereum haverá poucas compras.** Só tokens com até cerca de 33 horas podem ser provados com fontes gratuitas.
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
| Segunda fonte | GoPlus | GoPlus | Discordância recusa ou espera |

**Alerta em posição aberta** só sai de um fato lido, nunca de uma fonte que falhou. Pausa, token não transferível e venda simulada que falha marcam a posição como sem valor. Os outros alertas fazem vender pelo preço.

## 3. Hipóteses e defeitos

| Item | Situação | Evidência | Causa, impacto e decisão |
|---|---|---|---|
| O imposto zero da GoPlus prova que não há imposto | **Refutado** | Tokens reais novos traziam 0 com `is_in_dex` igual a 0 | Ela responde zero antes de medir. Só vale quando este mercado está na lista dela |
| A lista de donos da GoPlus está em dia | **Refutado** em tokens novos | Um token em que ela dava 100% ao criador e uma só carteira, já com dezenas de donos na cadeia | A lista passou a vir da cadeia. Discordância espera |
| O nó público da Solana entrega as maiores carteiras | **Refutado** | `getTokenLargestAccounts` recusado em 5 de 5 | Lida a lista completa, com a soma conferida contra a oferta |
| Liquidez de V3 e V4 pode ser provada de graça | **Confirmado, com limite** | Posições reais lidas, com dono e faixa de preço | Quase sempre o dono é uma carteira comum, que pode retirar tudo. Recusa |
| Taxa do mercado não esconde risco | **Refutado** | Mercados V4 reais com taxas de 90% a 99,99% | Taxa acima de 5% recusa |
| Uma carteira com delegação (EIP-7702) parece um contrato | **Confirmado** como risco, tratado | Teste `p2 seguranca ethereum liquidez` | Conta como carteira |
| A auditoria melhora o resultado | **Inconclusivo** | Falta amostra de operações | Precisa de uso real |

## 4. Premissas novas

Foram escolhidas antes de qualquer operação e não foram validadas: **95% da liquidez presa**, **oito carteiras com saldo até 2% diferente somando 10%**, **taxa do mercado até 5%** e **trava com mais de 24 horas pela frente**. Todas só endurecem a regra. Mudar qualquer uma abre outra coorte.

## 5. Rede real, fora da suíte

| Amostra | Resultado |
|---|---|
| Solana, 7 mercados, com vendas supostas por nós | 5 aprovados, 1 recusado (62 de 62 transações no mesmo bloco), 1 sem prova do criador |
| Solana, 8 mercados novos, com vendas reais da cotação | 6 aprovados, 1 sem prova do criador, 1 ainda sem análise da GoPlus |
| Ethereum, 11 mercados V2, V3 e V4 | Nenhum aprovado: 7 recusados e 4 sem prova |

Cada auditoria usou 5 consultas na Solana e de 2 a 9 na Ethereum. Amostra pequena e escolhida entre tokens em destaque: não representa a rede.

## 6. Limites

1. **Ethereum só até cerca de 33 horas.** O nó gratuito entrega 9.900 blocos de eventos. Token mais antigo fica em espera.
2. **Depende da troca de nó da frente B.** Os nós que estão hoje em `src/152` só entregam 100 blocos de eventos, e assim a Ethereum fica sempre em espera.
3. **A Honeypot.is não foi testada na Ethereum real:** este ambiente não alcança o site. O formato é o que o motor já usa na BNB.
4. **Contratos de trava dependem da GoPlus** para o nome e o prazo. A cadeia confirma só o saldo. Nenhum caso real foi visto.
5. **Donos com mais de uns 14 mil registros** não cabem em uma resposta na Solana. O token espera.
6. **Não detecta** o mesmo dono em carteiras com saldos diferentes, nem venda em massa futura.
7. **Saldo guardado dentro do contrato central do V4** é tratado como do mercado.

## 7. Testes

11 grupos `p2 seguranca`, com 1.582 verificações: cada critério passando, reprovando e sem dado, consulta a consulta, respostas estragadas ao acaso, fontes que caem, memória, disco e tela. `--decisoes` é idêntico ao da build 529. O resultado da suíte no Windows está no PR.
