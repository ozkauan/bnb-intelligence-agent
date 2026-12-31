# Rodada P2: BNB, Solana e Ethereum ao mesmo tempo em Paper Mode

31/12/2026. Relatório único para a revisão. O detalhe de cada frente está no relatório dela. **Sem merge, publicação, instalação ou número de build.** Nada aqui usa dinheiro, carteira ou assinatura.

## 1. Conclusão

- **As três redes operam juntas em simulação.** A BNB continua no motor V7.4. Solana e Ethereum têm um ciclo novo, um por rede, com carteira, custos, regras, coorte, arquivos e relatórios próprios.
- **O motor da BNB não mudou.** `--decisoes` é idêntico ao da 529, nas 84.076 linhas. O hash da decisão mudou por causa de uma linha de tela em `src/22`, com a prova registrada em `src/40`.
- **As redes novas vêm desligadas.** O botão "Ligar as três redes", na tela Redes, liga tudo.
- **Com os sites reais, a Solana fez um ciclo completo sozinha**, com prejuízo de US$ 1,00. A Ethereum ainda não comprou pelas regras de verdade (seção 7).
- **Haverá poucas compras, principalmente na Ethereum.** Os critérios foram mantidos ou endurecidos, e nenhuma compra é forçada.
- **Nada aqui prova lucro.** A rodada entrega a operação e o registro. A resposta depende de semanas de amostra.

## 2. O que foi pedido e onde está

| Pedido | Situação | Onde |
|---|---|---|
| Scanner simultâneo | Pronto | [Scanner](REVISAO-P2-SCANNER.md) |
| Auditoria específica de cada rede | Pronta | [Segurança](REVISAO-P2-SEGURANCA.md) |
| Compras, monitoramento e vendas automáticas simuladas | Prontos | Seção 3 |
| Carteiras independentes e custos por rede | Prontos | Seções 3 e 4 |
| Registro, conclusões pós-operação e relatórios de 1h, 6h, 12h, 24h e acumulado | Prontos, nas três redes | [Análise](REVISAO-P2-ANALISE.md) |
| Hipóteses em Shadow, sem mudar regras (P2.1) | Prontas, desligadas | [Hipóteses](REVISAO-P2-HIPOTESES.md) |
| "Demais instruções da P2" | **Não chegaram a este projeto** | Pedidas ao Kauan |

## 3. Como o ciclo funciona

1. O scanner entrega mercados com preço atual. O ciclo aplica os três perfis com os limites de fábrica, exige 12 minutos de gráfico e confere o custo de ida e volta.
2. A auditoria precisa aprovar. Dúvida espera, e nunca libera.
3. A ordem espera duas cotações novas. Na execução, tudo é conferido outra vez, com segundo preço de outra fonte e auditoria válida.
4. As posições têm uma linha de execução só delas, a cada 5 s. Uma auditoria lenta ou outra rede parada não atrasa uma saída.
5. As saídas são as da BNB, mais o alerta crítico da auditoria. Sem preço por 30 minutos, a posição é isolada e conta como perda total nos limites. **Ela não é vendida por um valor inventado.**

**Carteira.** US$ 300 por rede. Cada compra e venda é gravada em um livro com assinatura encadeada e cópia. Livro ilegível para tudo e fica guardado, sem recomeçar do saldo inicial. Com dano parcial, o que é provável volta e as compras esperam a sua liberação. F12 desliga as compras das redes, e as saídas continuam.

## 4. Custos

Gas ou taxa são lidos na rede a cada cinco minutos, e a premissa da tabela é o piso. Entram ainda taxa do pool, impacto pelas reservas reais, desvio de 1%, imposto, autorização, falhas e o depósito da Solana, devolvido no fim.

| Ida e volta em um pool de US$ 30 mil, com leituras de 31/12/2026 | US$ 5 | US$ 25 |
|---|---|---|
| Solana | cerca de 4,5% | não calculado |
| Ethereum, gas de 0,47 gwei | 9,2% | 4,2% |
| Ethereum, se o gas for a 2 gwei | 26%, **não compra** | 7,6% |

**Decidido pelo Kauan em 31/12/2026:** a Ethereum fica com US$ 5, igual às outras redes. Quase todo o custo dela é gas, então os resultados devem ser lidos com isso em mente.

## 5. Defeitos achados na integração

Todos em código novo desta rodada. Nenhum chegou a uma versão publicada.

| Defeito | Situação | Causa e impacto | Correção e teste |
|---|---|---|---|
| As duas fontes da confirmação podiam ser a mesma | Confirmado, corrigido | Um mercado em confirmação já tem preço pela cadeia, e a segunda pergunta ia à cadeia também. A compra esperava e expirava | A segunda fonte é escolhida pela origem. `p2 conjunto ciclo` |
| Uma compra em espera parava o scanner daquela rede | Confirmado **só com os sites reais**, corrigido | Cada confirmação pedia a cotação outra vez, a cada poucos segundos, e um mercado parado voltava para a espera sem fim. Isso gastou a cota: em minutos, 84 de 85 mercados ficaram sem preço atual | A espera usa a leitura da cadeia feita com as posições, sem pedido próprio, e o que expira descansa dois minutos. `p2 ciclo confirmacao` e `compra` |
| A recusa da auditoria sumia do registro | Confirmado, corrigido | Uma recusa anterior por dado que faltava calava as seguintes por 30 minutos | A auditoria é sempre registrada, e dado que falta virou espera. `p2 conjunto recusa` |
| Uma consulta à rede nascia ligada | Confirmado, corrigido | O preço depois da venda começaria sozinho ao atualizar | Nasce desligada e liga junto com as redes. `p0 contrato opcoes e telas` |
| A autorização da Ethereum não acompanhava o gas | Confirmado, corrigido | Custo fixo da tabela, baixo demais com gas alto | Sobe na mesma proporção. `p2 contrato contas` |
| A tela das hipóteses lia uma lista enquanto ela era gravada | Confirmado, corrigido | Falha ocasional na aba | `p2 hipoteses leitura` |

Três testes antigos mudaram, com motivo: a análise pós-operação, passiva, vem ligada junto com a coleta. O pacote de diagnóstico passa a levar as operações dela. E as fontes da auditoria não são nós.

### Revisão independente do commit `9b24506`

Outra conversa do Claude, que não escreveu este código, revisou o conjunto e achou nove pontos. **Todos procedem e foram corrigidos.** Nenhum deixava comprar um token sem auditoria aprovada. Cada teste falha em `9b24506` e passa agora. Os grupos se chamam `p2 revisao`.

| Defeito | Causa e impacto | Correção | Teste |
|---|---|---|---|
| Venda calculada com liquidez que já tinha saído | Sem o nó da cadeia, a profundidade antiga valia por até 10 min. Com US$ 1 declarado, uma venda recebia US$ 4,78 | Uma cotação declarada mais nova limita o que o pool paga, na conta e no registro | `drenado` |
| Uma recusa passageira do disco parava as compras até reabrir | A falha só era limpa por uma posição aberta | O livro é tentado de novo a cada passagem. Enquanto falha, continua bloqueado | `disco` |
| Pico da carteira maior que o real depois da venda parcial | A metade vendida era contada duas vezes por alguns segundos, e a pausa por perda chegava antes da hora | O resto é recalculado na mesma hora | `pico` |
| Posição isolada fora dos relatórios, e livro crescendo 1 MB por dia | O relatório só via operações fechadas | O relatório mostra a posição isolada e a perda presumida ao lado do resultado, sem somar. Marca igual não é regravada | `isolada` |
| O preço depois da venda se perdia ao reabrir ou sem vaga | O pedido só existia na memória, e os recusados ocupavam os lugares | O livro retoma os vendidos das últimas 24 h. Eles têm lugar garantido e são perguntados primeiro | `reabrir`, `vagas` |
| Um recusado gastava a vaga da auditoria | A resposta repetida da memória contava como auditoria. Um contrato bom esperou 272 s | Só uma auditoria de verdade gasta vaga. O limite por passagem é o mesmo | `fila` |
| Relógio do Windows voltando 10 min atrasava a saída em 634 s sem o nó | A cotação nova parecia mais velha que a guardada | O scanner percebe a volta pelo contador e acerta as horas guardadas | `relogio` |
| Livro de zero byte deixava a carteira ilegível para sempre | Queda de energia na criação | Só esse caso, sem cópia e sem evidência anterior, começa de novo | `vazio` |
| O bloqueio depois de um dano podia se perder | A linha era gravada depois da recuperação, e uma recusa do disco a perdia | **Confirmado.** O bloqueio entra na mesma gravação da recuperação | `bloqueio` |

Um décimo ponto apareceu na suíte do Windows em `a7af5e3`, e existia antes da revisão. A análise só guardava o primeiro preço visto se ele viesse **antes** da compra. O relógio do Windows anda em passos de cerca de 16 ms, e a cotação e a compra podem ficar com a mesma hora. Aí o primeiro preço se perdia, só no registro da análise. Agora a mesma hora vale. O teste `p2 analise janela` força o empate: falha em `a7af5e3` e passa agora.

Nenhum parâmetro, limite ou critério mudou, e nenhum teste antigo mudou o que confere. No PumpSwap, a venda com pouca liquidez dá um pouco mais que a conta feita só com o saldo declarado (US$ 0,48 contra 0,43, com US$ 0,50 no lado que paga). A diferença é a reserva virtual desse formato, reduzida na mesma proporção.

## 6. O que foi testado

| Verificação | Resultado |
|---|---|
| Decisões do motor contra a 529 | Idênticas, 84.076 linhas |
| Suíte completa no Linux em `a7af5e3`, antes do décimo ponto | 489 grupos, 375.378 verificações, sem falhas |
| Suíte completa no Windows | Sem falhas em `c49ad3f`. Um grupo falhou em `a7af5e3`, com causa achada e corrigida (seção 5). O resultado do commit final está no [PR 66](https://github.com/ozkauan/bnb-intelligence-agent/pull/66) |
| Conjunto: scanner, auditoria, ciclo e registro reais, com sites fictícios | `p2 conjunto`: compra, parcial, reabertura no meio, trailing, registro igual à carteira, recusa, rede fora do ar e gas alto |
| Telas | Conferidas em imagem a 1366 e 1920 |

## 7. Rede real, fora da suíte

Feito em 31/12/2026, em uma pasta de teste, com os sites e nós reais. A Honeypot.is e um nó da BNB não são alcançados por este ambiente.

**Aplicativo inteiro, com as regras de verdade** (`Testes.exe --rede-real <minutos>`):

| Rodada | Solana | Ethereum | Compras |
|---|---|---|---|
| Antes da correção, 38 min | 85 mercados. Laudos: 3 aprovados, 1 recusado, 1 sem prova | 32 mercados. 2 recusados | Nenhuma. Aqui apareceu o defeito do scanner parado |
| Depois da correção, 40 min | Cerca de 20 mercados sem preço, estável, também durante a confirmação e com a posição aberta. Um mercado passou em tudo | Nenhum laudo: nada passou no mercado | **Uma, na Solana, comprada e vendida sozinha** |

**A operação da Solana usou só dados reais e as regras de verdade.** Foi o primeiro ciclo completo assim:

| Passo | O que ficou registrado |
|---|---|
| Entrada | Momentum, oportunidade 39 (o mínimo é 35), auditoria aprovada duas vezes, a segunda logo antes da compra. US$ 5 |
| Posição | 7 min 27 s, com o preço lido na cadeia. Melhor resultado líquido: −0,5%. Pior: −20,1% |
| Saída | Stop de 20%. US$ 3,9965 recebidos, resultado de **−US$ 1,0035** |
| Conta refeita à mão | 3,9777 brutos − 0,1020 de custos + 0,1209 do depósito devolvido = 3,9965. O caixa ficou em 298,9965 |
| Análise pós-operação | Entrada, extremos, custos e venda gravados. O julgamento da saída espera o preço de 1 h depois, e o teste terminou antes |

Uma operação com prejuízo não prova nada sobre a estratégia, nem para um lado nem para o outro. Na BNB e na Ethereum não houve compra, e **a Ethereum ainda não teve nenhum ciclo completo pelas regras de verdade**.

Nas duas rodadas houve três limites do nó da Solana (HTTP 429) e uma resposta perdida. O programa esperou e continuou, sem parar a outra rede.

Depois das correções da revisão, o aplicativo inteiro rodou mais 9 minutos com os sites reais, sem falha interna e sem compra.

**Caminho da compra e da venda** (`Testes.exe --prova-ciclo <pasta> <minutos>`). Preço, liquidez, reservas, custo e hora são reais. **A atividade do mercado foi escrita pelo teste**, para que a compra acontecesse, e o prazo caiu para 8 minutos. Na Ethereum, a auditoria real recusou os contratos, e o teste a trocou por uma aprovação suposta. **O resultado destas operações não diz nada sobre a estratégia e não entra em nenhum dado do programa.**

| Rede | O que aconteceu | Conferência |
|---|---|---|
| Solana | Compra de US$ 5, venda por prazo, US$ 4,40 recebidos | Refeita à mão: preço, taxa, impacto, desvio, taxa da rede e devolução do depósito |
| Ethereum, contrato 1 | Compra, venda da metade no alvo de 30% e do resto por prazo | O caixa é a soma das operações |
| Ethereum, contrato 2 | Compra e venda por prazo, US$ 4,46 recebidos | Idem |

As marcas das posições chegaram pela cadeia a cada 10 segundos. Dos 25 mercados da Solana auditados nas provas, 3 tiveram aprovação, 3 recusa e 19 ficaram sem prova. Boa parte da espera foi cota: a prova força muitas auditorias juntas.

## 8. Limites

- **Solana:** só PumpSwap. O scanner lê projetos divulgados no DEX Screener, e não todos os tokens novos. Poucos aparecem por hora.
- **Ethereum:** só Uniswap V2, V3 e V4 sem programa próprio, e tokens com até cerca de 33 horas. Nenhum token real passou na auditoria até agora. **É possível que fique dias sem comprar.**
- **V4:** a cadeia não prova que um pool ficou vazio.
- **Nós públicos e gratuitos**, sem garantia. Horas de uso não dizem como se comportam em dias.
- **A Honeypot.is não foi testada na Ethereum real**, porque este ambiente não alcança o site. Ela é uma segunda opinião.
- As premissas novas da auditoria e das hipóteses não têm base em dados do projeto. Estão nos relatórios delas.
- O computador do Kauan não foi testado.

## 9. Para usar, depois de autorizada e instalada

1. Abra **Redes** e clique em **Ligar as três redes**. Isso liga também o scanner e o Auto Paper da BNB.
2. A aba Operação mostra, para cada rede, o que ela está fazendo e por que não comprou.
3. A aba Análise traz as conclusões e os relatórios. Leia as três redes separadas. As amostras não se somam.
