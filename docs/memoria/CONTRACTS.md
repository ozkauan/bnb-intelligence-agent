# Contratos da segurança on-chain e dos dados de aprendizado

Atualizado em 29/12/2026. Situação: **publicado na 527**, com as consultas desligadas. Diz como as quatro frentes da rodada P0 trocam dados sem depender uma da outra. O código está em `src/100-Contratos.cs` e `src/100-JanelaEstudosCadeia.cs`, e a cadeia falsa dos testes em `tests/ContratosP0.cs`.

## Regras de todos

1. **O motor não sabe que os estudos existem.** Nenhum arquivo da parte `decisao` (`src/40-Compatibilidade.cs`) muda. O código de decisão continua com o hash da 526, `e40193a7311eaaef`, então a coorte e as 72 horas continuam. Exceção: a Frente C pode tocar em `13` a `16` e `84-RelogioMundial`, só com prova de equivalência em `Proofs`. O que muda o que chega ao motor fica atrás de opção desligada.
2. **Nada consulta a rede por padrão.** Toda consulta nova depende de uma opção de `Studies` e passa por `SpareChain.Now`. Nunca use `PublicApi.Rpc`, `Get` ou `FetchQuoteBatch` em um estudo.
3. **Dado ausente tem motivo e não tem valor.** `ReadingBoard.Put` recusa o contrário.
4. **Só o que já era conhecido.** `KnownAt` é a hora em que o programa soube, e nunca a hora do fato. O fato na cadeia fica em `BlockAt`.
5. **Hora sempre com `DateTimeKind.Utc`.** Hora sem fuso é recusada.
6. Um preço de estudo nunca vira cotação, ordem nem preço de execução.
7. Regra de estudo tem versão no campo `Rules`. Mudou o limite, muda a versão.

## Quem cuida de quê

| Frente | Arquivos novos | Testes | Pasta de dados e limite | Código, no máximo |
|---|---|---|---|---|
| A, rug pull | `src/101` a `109` | `tests/RiscoRug*.cs` | `estudos-cadeia/risco`, 50 MB | 90 KB |
| B, carteiras | `src/111` a `119` | `tests/Cadeia*.cs` | `estudos-cadeia/carteiras`, 100 MB | 100 KB |
| C, acesso, horários e Shadow | `src/121` a `129` | `tests/Rpc*.cs`, `tests/Horarios*.cs` | `estudos-cadeia/acesso`, 50 MB | 70 KB |
| D, dados | `src/131` a `139` | `tests/Aprendizado*.cs` | `estudos-cadeia/dados`, 500 MB | 90 KB |
| Integração | `src/100*`, `40-Compatibilidade` (lista de arquivos), telas, memória | `tests/ContratosP0.cs` | | 25 KB |

O pacote do atualizador aceita 2.097.152 bytes. A 526 usa 1.604.286. A soma dos limites deixa cerca de 118 KB livres.

**Pontos de contato:**

| Assunto | Dono | Quem usa |
|---|---|---|
| Decodificar `Swap` (V2, V3 e outros) e dizer quem enviou a transação | A, em `Swaps.Read` | B recebe `SwapFact[]` |
| LP, bloqueio, remoção, colapso e classe de risco | A | D |
| Endereços de bloqueadores | A, em `AddressBook` | B |
| Roteadores, corretoras, fábricas e plataformas de lançamento | B, em `AddressBook` | A |
| Criador, financiador e desfecho dos tokens anteriores | B. O colapso vem só da leitura `colapso_confirmado_utc` de A | A, D |
| Cota, cache, nós, consistência de bloco e prioridade | C, em `SpareChain.Now` | A, B |
| Horários de bloco, idade e qualidade das cotações | C | A, D |
| Rejeitados: quantos, acompanhados, sem vaga e por quê | C | D |
| Snapshots, resultados futuros, divisão cronológica e prontidão | D | Ninguém escreve nos arquivos de D |

## Peças

**Leitura (`StudyReading`) e quadro (`ReadingBoard`).** Todo indicador usa um só formato: nome, valor ou texto, estado, fonte, bloco, hora do bloco, hora em que o programa soube, cobertura de 0 a 1, confiança, limitação, versão das regras e `Operators`: quantos operadores diferentes disseram o mesmo (vazio quando não se aplica).

| Estado | Quando usar |
|---|---|
| `Proven` | Lido na cadeia. Exige o bloco |
| `Declared` | Uma API informou |
| `Estimated` | Heurística. Exige a limitação escrita |
| `Unknown`, `Failed`, `NotAsked` | Sem valor. Exigem o motivo |

- `ReadingBoard.Put(ativo, leitura)` valida, copia e registra em `indicadores.csv` quando muda.
- `ReadingBoard.At(ativo, momento)` devolve só o que já era conhecido naquele momento, sem consulta. `Before` é a leitura que D usa: com a mesma hora do relógio, que no Windows anda em passos de até 16 ms, a leitura fica de fora, porque não dá para provar que veio antes.
- A tela **Investigador › Risco e cadeia** mostra todas as leituras do token. Nenhuma frente precisa de tela própria para isso.

**Momentos (`Moments`).** `Moments.Listen("nome", m => …)` ouve cotações, avaliações, rejeições, ordens, entradas e saídas, depois de acontecerem. O ouvinte roda dentro do fluxo do programa: só anote e saia, em menos de 1 ms. Três falhas e ele para de ouvir, sem afetar a compra ou a venda. Avaliações chegam no ritmo do `decisions.csv`: quando algo muda, ou a cada cinco minutos.

**Acesso à cadeia (`ISpareChain`).** `Read` responde várias perguntas sobre o **mesmo bloco**. `Logs` diz até que bloco leu, e `Complete` falso não é "nenhum evento". Os dois esperam a rede: chame dentro de `Task.Run`. Prioridade: `Emergency`, `Position`, `Normal`, `Background`. `Other=true` pede outro operador, para confirmação independente. Até C entregar, `SpareChain.Now` responde "desligado". Nos testes, use `FakeChain`.

**Ciclo de cada frente.** Escreva em seus arquivos os métodos parciais que precisar. Os que ninguém escreve somem na compilação.

| Frente | Prefixo dos métodos em `MainForm` | Testes |
|---|---|---|
| A | `RiskStart`, `RiskTick`, `RiskClose`, `RiskExport`, `RiskReport` | `RiskTests` |
| B | `WalletStart`, … | `WalletTests` |
| C | `AccessStart`, … | `AccessTests` |
| D | `DataStart`, … | `DataTests` |

`Tick` roda uma vez por segundo na thread da tela. `Export` recebe a pasta do diagnóstico: leve só resumos, sem nada pessoal. `Report` aparece em **Laboratório › Segurança e dados**.

**Opções (`Studies`).** Já aparecem em Configurações. Tudo que consulta a rede vem desligado. Só a coleta de D vem ligada, porque guarda apenas o que o programa já recebe.

## Nomes das leituras

`_pct` vai de 0 a 100. `_n` é contagem, `_usd` é dólar, `_min` é minuto, `_s` é segundo, `_utc` é texto ISO.

- **A:** `lp_formato`, `lp_bloqueada_pct`, `lp_queimada_pct`, `lp_livre_pct`, `lp_maior_dono_pct`, `lp_criador_pct`, `lp_bloqueador`, `lp_desbloqueio_utc`, `lp_removida_pct`, `lp_remocoes_n`, `lp_adicoes_n`, `compras_reais_n`, `vendas_reais_n`, `vendedores_distintos_n`, `vendas_reais_usd`, `ultima_venda_min`, `maior_vendedor_pct`, `vendas_concentradas`, `liquidez_colapso`, `saida_possivel`, `risco_rug`, `risco_rug_evidencias`, `risco_rug_suspeitas`, `risco_rug_ausencias`, `lp_bloqueada_declarada_pct`, `lp_contrato_desconhecido_pct`, `lp_sem_dono_pct`, `vendas_por_hora`, `vendas_ida_volta_pct`, `transferencias_sem_troca_n`, `vendas_situacao`, `vendas_cobertura_pct`, `colapso_primeira_evidencia_utc`, `colapso_confirmado_utc`, `colapso_recuperado_utc`, `colapso_causa`.
- **B:** `bundle_grupos_n`, `bundle_pct`, `bundle_mesma_tx_n`, `vendas_coordenadas_n`, `insider_carteiras_n`, `insider_pct`, `insider_pre_lancamento_n`, `sniper_n`, `sniper_inicial_pct`, `sniper_restante_pct`, `sniper_recorrentes_n`, `criador_tokens_n`, `criador_colapsos_n`, `criador_esvaziados_n`, `criador_abandonos_n`, `financiador`, `financiador_tokens_n`, `concentracao_real_pct`, `concentracao_grupos_pct`, `concentracao_contratos_pct`, `concentracao_queima_pct`, `compradores_iniciais_n`, `compradores_iniciais_pct`, `compradores_novos_n`, `compradores_bloco_n`, `bundle_restante_pct`, `bundle_valores_repetidos_n`, `insider_pre_lancamento_pct`, `sniper_pressao_x`, `criador`, `ligadas_saida_pct`, `ligadas_vendas_n`.
- **C:** `cotacao_idade_s`, `cotacao_congelada`, `cotacao_divergencia_pct`, `cotacao_fora_de_ordem`, `liquidez_idade_s`. O atraso de cada nó é do nó, e não do token: fica em `cadeia_fontes.csv`, coluna `atraso_blocos`.

**Confirmação de colapso (A).** A resposta de um operador é evidência, não conclusão.

| Situação | `liquidez_colapso` | Estado | `Operators` |
|---|---|---|---|
| Suspeita inicial | sem valor | `Unknown` | vazio |
| Um operador respondeu | "queda vista por um operador", "sem queda em um operador" ou "valor intermediário em um operador" | `Estimated`, confiança baixa | 1 |
| Dois operadores diferentes concordam | "colapso confirmado" (os dois com 10% ou menos), "queda forte confirmada" (os dois com metade ou menos) ou "negado pela cadeia" | `Proven`, confiança alta | 2 |
| Divergência | "operadores discordam" ou "inconclusivo" | `Estimated`, confiança baixa | 1 |
| O segundo não respondeu | "confirmação incompleta". Ele ainda é perguntado mais três vezes, em 17 minutos | `Estimated`, confiança baixa | 1 |
| Ninguém respondeu | sem valor | `Failed` | vazio |

- `colapso_confirmado_utc` é a **única** prova de colapso para memória permanente, rótulo ou classe. Só existe com dois operadores, e `KnownAt` é a hora da confirmação. Depois de reabrir o programa, volta com a hora original: repetição é o mesmo fato.
- `colapso_primeira_evidencia_utc` é a hora do primeiro operador. É provisória e continua registrada mesmo se o segundo discordar.
- `saida_possivel` fica desconhecida até os dois concordarem. É a pior das duas contas, com fonte, bloco e hora do operador que a deu.
- `colapso_causa` é `Estimated` quando a retirada foi inferida pelas reservas, e `Proven` quando o evento `Burn` explica pelo menos metade do que sumiu.

**Vendas (A).** `vendas_reais_n` igual a zero só existe com o período todo lido, até o último bloco (`Proven`, cobertura 1). O mesmo vale para `lp_removida_pct` igual a zero. Nenhuma venda em leitura parcial é `Unknown`. Venda em leitura parcial é um mínimo, `Estimated`. `vendas_situacao` diz qual dos casos é.

Nome novo pode ser criado: siga o padrão e acrescente aqui no mesmo PR. D grava o que encontrar no quadro, sem lista fixa.

## Antes de entregar

1. `Testes.exe --contrato` e atualizar **só** `Current` da parte `estudo`. O hash de `decisao` não pode mudar.
2. `Testes.exe --decisoes` idêntico ao da 526.
3. Suíte do Windows verde no PR, com no máximo 2 minutos a mais por frente.
4. Medir memória, disco e requisições do que foi criado, e escrever no `REVISAO-*.md`.
5. Não editar AGENTS.md, ROADMAP.md nem `docs/memoria/`, fora esta lista de nomes. Mande a conclusão no PR, e a integração registra.
