# Contratos da rodada P1.1

Atualizado em 31/12/2026. Confiabilidade operacional e integridade financeira, pedida pelo Kauan em 30/12/2026. **Integrada** no PR 47 e incluída na build 529 (PR 60). Durante a rodada, sem merge, publicação, instalação nem número de build. [Relatório](../../REVISAO-RODADA-P11.md). As regras da [P0](CONTRACTS.md#regras-de-todos) e da [P1](CONTRACTS-P1.md) continuam valendo. Aqui está só o que é novo.

## Base e entrega

- **Base e integração:** `claude/project-thread-0xb81h`, criada de `5c98c35`, a ponta do PR 46. O commit dos contratos é a base; depois dele, a mesma branch recebe as frentes prontas. Os PRs 37 e 46 não recebem nada desta rodada.
- **Cada frente:** uma branch e um PR em rascunho, com base nessa branch. Ninguém além da integração faz push nela. Defeito achado na junção volta para a frente dona.
- Material do Claude Duet (laboratórios 43 a 47): chegou em 30/12/2026, depois das frentes prontas. Cada uma repetiu em C# a parte dela, em um PR novo sobre a integração. É evidência a conferir, e não especificação. O pacote fica nos arquivos do projeto do Kauan, fora do repositório.

## Quem cuida de quê

| Frente | Arquivos novos | Prefixo em `MainForm` | Testes | Arquivos existentes que pode mudar |
|---|---|---|---|---|
| A, integridade financeira | `src/240` a `249` (decisão) | `Vault` | `Integridade*.cs`, grupos `p1.1 integridade` | `06`, `20`, `27` (gravação e bloqueio), `30`, `74`, `79`, `90` |
| B, saídas | `src/251` a `254` (decisão), `164` a `169` (estudo) | `Lane` | `Saidas*.cs`, `p1.1 saidas` | `13`, `14` (`FetchQuoteBatch`, `ExactRow`), `24`, `42`, `160` a `163`, `201`, e `25`, `27`, `88` só na chamada, para dizer o uso |
| C, scanner | `src/182` a `185` (decisão), `186` a `189` (estudo) | `Fresh` | `DescobertaPlano*.cs`, `p1.1 scanner` | `14` (`Scan`), `25`, `12` (`GeckoRate`), `180`, `181` |
| D, custos | `src/175` a `179` (estudo) | `Cost` | `Custos*.cs`, `p1.1 custos` | `170` a `174`, `73` só com aviso à integração |
| E, prontidão | `src/230` a `239` (estudo) | `Ready` | `Prontidao*.cs`, `p1.1 prontidao` | `67` (aba em Diagnósticos) |
| F, integração | `src/202` a `209`, `250` | | `ContratosP11.cs`, `IntegracaoP11.cs` | todos os outros |

Dois donos no mesmo arquivo: mudança pequena, em linhas próprias. Quem precisar de outro arquivo fala antes com a integração.

## Opções do motor: `EngineLab` (`src/250`)

Mudança que pode alterar uma decisão com a carteira íntegra fica atrás de uma opção, **desligada de fábrica**.

| Chave | Constante | Frente |
|---|---|---|
| `filas_saida` | `EngineLab.ExitQueues` | B |
| `scanner_corrigido` | `EngineLab.Scanner` | C |

- `EngineLab.On(chave)` pode ser lido de qualquer thread. Leia uma vez por operação, para não trocar de regra no meio.
- **Desligada:** o caminho é o código de antes, linha por linha, e `ReplayKey()` é igual, caractere por caractere.
- **Ligada:** a chave entra no fim de `ReplayKey()` (`|motor=...`). Fila, replay, Shadow, histórico e coorte se separam sozinhos. Desligar volta à coorte anterior.
- `EngineLab.Differ(opção, situação, ca, referência, experimental)` grava uma linha em `motor_experimental` **cada vez** que a opção fez o motor agir diferente da referência. É a evidência que o Kauan pediu.
- A escolha fica em `motor-experimental.json`, na tela **Agente › Limites e custos**. Trocar pausa o Auto Paper e cancela as filas. Arquivo ilegível desliga tudo e é preservado.
- Nos testes, use `EngineLab.Use(new[]{...})` e termine com `P11Clean()`.

**Exceção da frente A.** Recuperação, gravação segura, conciliação e o bloqueio de novas entradas quando a integridade não pode ser provada **não têm opção**: ficam sempre ativos. É proteção pedida pelo Kauan, só age com a carteira danificada ou sem gravação, e nunca impede uma saída que possa ser gravada. Com a carteira íntegra, nada muda, e `--decisoes` prova isso.

## Evidências para a prontidão: `ReadyFeed` (`src/202`)

`ReadyFeed.Put(chave, bom, total, motivo, rede, estratégia)` publica **um fato que se soma**: tanto de bom em tanto de total, agora. Nunca percentil, média nem total da sessão. "p95 até 60 s" vira um fato por queda, bom quando foi vista em até 60 s. O motivo é obrigatório quando nem tudo foi bom. Quem decide, grava ou vende usa `ReadyFeed.Tell`, que nunca lança erro.

| Chave | Frente | Um fato é | Bom é |
|---|---|---|---|
| `conciliacao_financeira` | A | Uma conferência de uma carteira. O campo da estratégia leva o **nome da carteira** | Saldo, posições, histórico e PnL concordam |
| `reabertura_integra` | A | Uma abertura do programa | Dados provados completos, sem cópia antiga aceita sem prova |
| `falha_gravacao_resolvida` | A | Uma falha de gravação | Resolvida sem perder nada |
| `saida_preco_em_dia` | B | Segundos com posição aberta | Segundos com cotação utilizável |
| `saida_queda_detectada` | B | Uma queda | Detectada em até 60 s |
| `scanner_cobertura` | C | Um pool comparável | Visto pelo scanner em uso |
| `scanner_em_dia` | C | Um pool | Primeira cotação em até 120 s da criação |
| `custo_conciliado` | D | Uma operação encerrada | A conta refeita bate com a da carteira |

Sem publicação, o critério é **insuficiente**, e nunca zero. Build, motor, coorte e janela são carimbados pela frente E. Nenhum critério autoriza dinheiro real, e nenhum percentual geral de prontidão existe.

## Cota das fontes

A frente B é dona do acesso ao DEX Screener. Ordem: saídas, ordens, scanner, estudos, redes. A reserva das saídas não é usada por ninguém abaixo. A soma nunca passa do limite do provedor, e `Retry-After` é obedecido por quem o recebeu. A frente C não aumenta as consultas em nenhuma fonte.

## Hashes

- Arquivo que o motor executa, mesmo só com a opção ligada, é da parte `decisao`. `162` passou para ela, com `182` a `185` e `240` a `259`.
- Mudou um arquivo de decisão: rode `--decisoes` com as opções desligadas, compare com a 527 (84.076 linhas) e só então troque `Compatibility.Round`. Mudou um estudo: troque `Study`. `Testes.exe --contrato` mostra os dois. Na junção, a integração recalcula e refaz as provas.

## Antes de entregar

1. Suíte verde no Windows, no PR da frente.
2. `--decisoes` e `--decisoes-estudos` idênticos à 527, com as opções desligadas.
3. `--decisoes-motor saida.txt [opções]`: só a linha `CHAVE` pode mudar, porque regras e contas não mudam nesta rodada. O que muda fica demonstrado em teste próprio, com cada diferença explicada.
4. Só dados fictícios nos testes. Nada do histórico do Kauan entra no repositório, que é público.
5. Um `REVISAO-P11-<ASSUNTO>.md` curto: por defeito ou hipótese, confirmado, refutado ou inconclusivo, com evidência, causa, impacto, correção, teste e limites.
6. Na memória, cada frente edita só `BUG_HISTORY`, `EXPERIMENTS`, `API_HEALTH` e, na A, `RECOVERY`. A integração cuida do resto.
7. Código novo: até cerca de 60 KB por frente. O autoteste continua abaixo de 20 s.
