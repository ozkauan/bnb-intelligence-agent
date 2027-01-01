# Contratos da rodada P2

Atualizado em 01/01/2027. BNB Chain, Solana e Ethereum ao mesmo tempo em Paper Mode, pedida pelo Kauan em 31/12/2026. Em 01/01/2027 chegou o documento completo da rodada, que substitui as instruções anteriores onde diverge. **Em andamento.** Sem merge, publicação, instalação nem número de build. As regras da [P0](CONTRACTS.md#regras-de-todos), da [P1](CONTRACTS-P1.md) e da [P1.1](CONTRACTS-P11.md) continuam valendo. Aqui está só o que é novo.

- **P2.0:** operação completa nas três redes (frentes A a D). É a primeira entrega, em um só PR rascunho.
- **P2.1:** hipóteses e refinamentos (frente E). Corre em paralelo e nunca atrasa a P2.0.

## A decisão principal

**A BNB Chain continua no motor V7.4**, com as mesmas carteiras, regras e decisões (`--decisoes` idêntico). **Solana e Ethereum usam um ciclo novo**, um por rede, com carteira, coorte, custos, cota e arquivos próprios. O motor não lê nada do ciclo novo, e o ciclo novo não escreve nada do motor. A frente D converte os registros da BNB para o formato comum.

## Base e entrega

- **Base e integração:** `claude/project-thread-qjzwm8`, criada da `main` em `1551b71`. O commit dos contratos é a base, e depois a mesma branch recebe as frentes prontas.
- **Cada frente:** a sua branch e um PR em rascunho com base nessa branch. Ninguém além da frente A faz push nela.

## Quem cuida de quê

| Frente | Arquivos novos | Prefixo em `MainForm` | Testes | Pasta | Arquivos existentes que pode mudar |
|---|---|---|---|---|---|
| A, ciclo, custos e integração | `src/300` a `309` | `Desk` | `Redes2*.cs`, `p2 ciclo` | `redes-paper/<rede>` | todos os outros |
| B, scanner | `src/260` a `269` | `Tri` | `Tres*.cs`, `p2 scanner` | `estudos-cadeia/redes-scanner/<rede>`, 60 MB por rede | `150` a `154`, `201` (acréscimos) |
| C, segurança | `src/280` a `289` | `Safe` | `Seguranca*.cs`, `p2 seguranca` | `estudos-cadeia/redes-seguranca/<rede>`, 60 MB por rede | nenhum. Precisa de `151` ou `152`: fala com a B |
| D, análise e relatórios | `src/270` a `279` | `Post` | `Pos*.cs`, `p2 analise` | `pos-operacao`, 100 MB | nenhum |
| E, hipóteses | `src/290` a `299` | `Idea` | `Hipoteses*.cs`, `p2 hipoteses` | `hipoteses`, 50 MB | nenhum |

As telas são abas da tela **Redes**: cada frente entrega `…Page`. O código desta rodada fica fora da parte `decisao`, que é só da BNB. A exceção é o `22`, que ganhou a linha da tela nova.

## Como as peças se encontram

| Peça | Dono | Uso |
|---|---|---|
| `NetDesks.Register(scanner)`, `NetDesks.Scanner(rede)`, `NetDesks.Safety` | A | Cada frente se registra no seu `…Start`. Falta uma peça, o ciclo não compra e diz o motivo |
| `INetScanner` (`src/300`) | B implementa | `Candidates` sem filtro de compra, `Price` só do que é atual, `Hold` para posições e ordens, `Fresh` antes de comprar, `Cross` com o preço das reservas na cadeia, `Follow` para o depois da venda. O vendido (`sold`) nunca fica sem vaga |
| `ISafetyDesk` e `SafetyVerdict` | C implementa | `Allows` libera a compra. `Critical` justifica a saída, e só com fato lido |
| `TradeFeed` (`src/270`) | D | O ciclo publica compra, marcação, venda e recusa com todos os motivos |
| `NetRules` e `NetMath` (`src/301`) | A | Regras como valores e contas puras. A frente E usa as mesmas, nunca uma cópia |
| `NetScope` e `NetSum` (`src/306`) | A | A rede escolhida nas telas e as contas por carteira. Os capitais nunca são somados como saldo |
| `MarketFeed` | B publica | Toda cotação lida, com motivo quando não há preço |

**Threads.** O ciclo tem duas por rede: uma só para posições, a cada 5 s, e outra para candidatos, que espera a auditoria. `Candidates`, `Hold`, `Follow`, `Price`, `Health` e `Last` respondem da memória, na hora. `Fresh`, `Cross` e `Audit` esperam a rede. Nada disso roda na thread da tela.

**Falhas.** Uma rede parada não para as outras. 429 do DEX Screener vale para o computador inteiro: o scanner cala, e a saída usa a leitura da cadeia quando o formato do pool permite, com a origem escrita.

## Opções (`StudiesP2`)

| Chave | Padrão | O que faz |
|---|---|---|
| `operar_solana`, `operar_ethereum` | desligada | Scanner, auditoria e compras simuladas da rede. É a chave das consultas da B e da C |
| `posicoes_redes` | sempre ligada, fora da tela | Cotação do que está em posição. Sem posição, não consulta nada. Desligar a rede para as compras e nunca abandona uma posição |
| `pos_operacao` | ligada | Análise pós-operação. Não consulta nada |
| `depois_da_venda` | desligada, e liga junto com a rede no botão da tela Redes | Preço por até 24 h do que foi vendido ou rejeitado, com a sobra da cota |
| `hipoteses` | desligada | Shadow. Não consulta nada |

## Regras de compra e saída nas redes novas

O dinheiro e os limites de cada rede estão em [STRATEGIES](STRATEGIES.md#solana-e-ethereum-rodada-p2-não-publicada). O resto parte dos padrões da carteira única da BNB: três posições, três perfis, stop líquido de 20%, alvo de 30% com venda de metade, trailing de 12 pontos, 120 minutos. Todas as ordens de verificação de [STRATEGIES](STRATEGIES.md#entrada) continuam, com estas trocas:

1. **Só pool com profundidade conhecida:** a frente B lê na cadeia e põe na cotação `DepthUsd`, `RealUsd` e `FeePct`. O PumpSwap tem reserva virtual, e sem ela lida não há compra. Pool concentrado (V3, V4) só com profundidade e taxa lidas. Um impacto inventado seria um preço inventado.
2. **Segundo preço:** as reservas lidas na cadeia (`Cross`), com até 15% de diferença. Sem ele, não compra.
3. **Gráfico:** candles de um minuto montados com as cotações do próprio mercado. São exigidos 12 minutos observados. Falha no meio não é preenchida.
4. **Segurança:** o laudo da frente C, refeito na execução. Desconhecido espera e nunca libera.
5. **Custo da rede lido há até 15 minutos** para comprar. Para vender, vale o último conhecido, porque falta de dado não pode prender uma posição.

6. **Rede degradada não compra:** com `NetHealth.Degraded`, as compras param e as posições seguem com o preço de mercado.
7. **Limite do contrato:** compra acima de `MostTokens` é recusada, como alerta de segurança.

Mudar uma regra, o scanner ou a auditoria muda a coorte daquela rede.

## Antes de entregar

1. Suíte verde no Windows, no PR da frente. Só dados fictícios nos testes, e nenhum teste chega à rede real.
2. Prova com a rede real fora da suíte, com moderação: DEX Screener, GeckoTerminal, GoPlus e os nós públicos liberados neste ambiente. Diga o que foi lido de verdade e o que só foi simulado.
3. `--decisoes` idêntico ao da 529.
4. Um `REVISAO-P2-<ASSUNTO>.md` curto, no formato de sempre. O repositório é público.
5. Na memória, cada frente edita só `BUG_HISTORY`, `EXPERIMENTS` e `API_HEALTH`. A frente A cuida do resto.
6. Não mexa no hash `Study` de `src/40`: a integração recalcula. Para a sua suíte passar, troque só na sua branch, em um commit separado.
