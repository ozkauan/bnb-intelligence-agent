# Rodada P2: BNB, Solana e Ethereum ao mesmo tempo em Paper Mode

31/12/2026. Relatório único para a revisão. O detalhe de cada frente está no relatório dela. **Sem merge, publicação, instalação ou número de build.** Nada aqui usa dinheiro, carteira ou assinatura.

## 1. Conclusão

- **As três redes operam juntas em simulação.** A BNB continua no motor V7.4. Solana e Ethereum têm um ciclo novo, um por rede, com carteira, custos, regras, coorte, arquivos e relatórios próprios.
- **O motor da BNB não mudou.** `--decisoes` é idêntico ao da 529, nas 84.076 linhas. O hash da decisão mudou por causa de uma linha de tela em `src/22`, com a prova registrada em `src/40`.
- **As redes novas vêm desligadas.** O botão "Ligar as três redes", na tela Redes, liga tudo.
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

## 6. O que foi testado

| Verificação | Resultado |
|---|---|
| Decisões do motor contra a 529 | Idênticas, 84.076 linhas |
| Suíte completa no Linux | 424 grupos. Quatro falharam na primeira passada e passam depois das correções acima |
| Suíte completa no Windows | No [PR 66](https://github.com/ozkauan/bnb-intelligence-agent/pull/66) |
| Conjunto: scanner, auditoria, ciclo e registro reais, com sites fictícios | `p2 conjunto`: compra, parcial, reabertura no meio, trailing, registro igual à carteira, recusa, rede fora do ar e gas alto |
| Telas | Conferidas em imagem a 1366 e 1920 |

@@REAL@@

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
