# Contratos da rodada P1

Atualizado em 30/12/2026. Situação: **integrada no [PR 46](https://github.com/ozkauan/bnb-intelligence-agent/pull/46), em revisão**, sem merge nem publicação. [Relatório](../../REVISAO-RODADA-P1.md). As [regras da P0](CONTRACTS.md#regras-de-todos) continuam valendo todas. Aqui está só o que é novo. O código está em `src/200*`, `src/201-AcessoWeb.cs` e `src/150-Redes.cs`.

## Base e entrega

- **Base:** `claude/p1-base`, criada de `aae37fc`, a ponta do PR 37. O PR 37 não recebe nada da P1, porque é a versão de transição do atualizador e precisa caber em 2 MiB.
- **Cada frente:** uma branch e um PR em rascunho, com base em `claude/p1-base`. A integração junta tudo na branch dela e abre o PR consolidado.
- **Defeito** encontrado na integração volta para a frente dona do código.
- **Sem número de build.** Sem merge, publicação ou instalação.

## Quem cuida de quê

| Frente | Arquivos novos | Prefixo em `MainForm` | Testes | Pasta e limite de disco | Arquivos já existentes que pode mudar |
|---|---|---|---|---|---|
| A, cotações e saídas | `src/160` a `169` | `Quote` | `Confiabilidade*.cs` | `cotacoes`, 50 MB | `69`, `121` a `123`, `201` |
| B, scanner | `src/180` a `189` | `Scout` | `Descoberta*.cs` | `descoberta`, 50 MB | `83-Rejeicoes`, `84-*Rejeicoes`, `84-CotaExperimental`, `124` |
| C, operação e replay | `src/190` a `199` | `Case` | `Operacao*.cs` | `operacoes`, 100 MB | `11`, `81`, `82`, `48`, `91` |
| D, execução | `src/170` a `179` | `Exec` | `Execucao*.cs` | `execucao`, 50 MB | nenhum |
| E, redes | `src/150` a `159` | `Net` | `Multichain*.cs` | `redes/<rede>`, 60 MB por rede | nenhum |
| F, forense | `src/210` a `219` | `Forensic` | `Forense*.cs` | `forense`, 100 MB | `101` a `119` |
| G, modelos | `src/136` a `139`, `220` a `229` | `Model` | `Modelos*.cs` | `modelos`, 100 MB | `131` a `135` |
| H, integração | `src/200` a `209` | | `ContratosP1.cs`, `IntegracaoP1.cs` | | todos os outros |

- Código de cada frente: até cerca de 150 KB. O autoteste precisa continuar abaixo de 20 s.
- **Nenhum arquivo da parte `decisao` muda.** Quem achar que precisa fala antes com a integração. O hash `10463bed6ef8e08c` fica igual.
- Em `src/40-Compatibilidade.cs` só muda o hash `Study`, com `Testes.exe --contrato`. As faixas `150` a `299` já estão na lista. Na junção, a integração recalcula.
- Os testes entram pelos métodos `QuoteTests`, `ScoutTests`, `CaseTests`, `ExecTests`, `NetTests`, `ForensicTests` e `ModelTests`, com nomes de grupo que começam com `p1 `.

## Peças novas

| Peça | Para quê |
|---|---|
| `AssetKey` e `Chains` | Identidade única: `rede\|ativo\|mercado\|dex`. `AssetId` é `rede\|ativo`. O símbolo nunca é identidade. Endereço da Solana mantém maiúsculas e minúsculas |
| `StudiesP1` | As opções da rodada, já criadas. **Todas desligadas**, inclusive as que não consultam nada |
| `LogTaps.Listen(estudo, registro, …)` | Ouve o que o programa já grava (`api_health`, `quotes`, `decisions`, `execution`, `position_events`, `quote_cross`, `ciclos` e outros). Mede o motor sem uma linha no código de decisão |
| `SpareWeb.Now.Ask(…)` | Toda consulta HTTP nova. Conta o que o agente usou no último minuto, guarda uma reserva para ele e dá a cada rede uma parte separada |
| `MarketFeed` | Uma observação de mercado de qualquer rede (`MarketPoint`) e o custo de cada rede (`NetworkCost`). E publica, e A publica as outras fontes. D, F e G ouvem |
| `StudyPage` | Uma tela em **Laboratório › Experimentos**. O método `…Page` pode rodar antes do `…Start` |

**`LogTaps` e `Moments`:** o ouvinte roda na thread de quem gravou, às vezes dentro da trava dos registros. Copie o que importa e saia em menos de 1 ms, sem rede e sem esperar outra trava. Três falhas e ele para de ouvir.

**`SpareWeb`:** só aceita `https`, fonte registrada e estudo ligado. Fonte nova entra com `SpareWeb.Register`, com o limite documentado e o lugar de onde ele veio. A soma das redes nunca passa do limite menos a reserva. Limite recebido (429) para a fonte inteira. Falha para só aquela rede. Nunca use `PublicApi.Get`, `Rpc` ou `FetchQuoteBatch`. Na BNB Chain, a leitura de cadeia continua em `SpareChain`. `SpareQuota` fica como está, para o Shadow, e entra na conta do `SpareWeb`.

**`MarketPoint`:** sem preço exige o motivo. `SourceAt` vazio quer dizer que a fonte não informou a hora, e a idade é desconhecida. Um ponto nunca vira cotação, ordem ou preço do motor.

**Testes conjuntos (`tests/IntegracaoP1.cs`).** `HostileWeb` imita fontes que atrasam, mentem, mandam página de erro, limitam e caem. Quem consulta a web escreve uma resposta boa para as próprias URLs em `QuoteWeb`, `ScoutWeb` ou `NetWeb`. `FakeWeb` serve para os testes da frente. `--decisoes-estudos` e `--consumo` já rodam com a rodada toda ligada e essas fontes. Nenhum teste pode chegar à rede real.

## Pontos de contato

| Assunto | Dono | Quem usa |
|---|---|---|
| Limites por provedor e prioridade | A mantém `201`. A assinatura de `ISpareWeb` só muda com a integração | B, E |
| Identidade e nomes das redes | E, em `Chains` | todos |
| Custo por rede (`NetworkCost`) | E | D |
| Resultado por operação simulada, com a diferença separada por componente, pela `PositionId` | D | C |
| Períodos sem preço confiável por posição | A | C |
| Nome, hora e regra de cada sinal forense, no `ReadingBoard` | F | G |
| Leitura para treino | G, com `ReadingBoard.Before` e só o que era conhecido antes | |

- G treina por rede e por coorte, com o campo `rede` de cada amostra (`bsc`, `solana`, `ethereum`). Mistura é recusada. Dado sintético usa outro `Origin` e fica fora do treino do mercado real.
- Nome novo de leitura segue o padrão da P0 e entra na lista do PR da frente.

## Antes de entregar

1. Suíte verde no Windows, com o PR em rascunho. O `verificar.yml` da base roda a suíte em três partes e só avisa quando o código passa de 2 MiB antes da versão de transição. `publicar.yml` continua recusando.
2. `--decisoes` e `--decisoes-estudos` idênticos à 527: 84.076 linhas.
3. Medir memória, disco, requisições e tempo na tela do que foi criado.
4. Um `REVISAO-P1-<ASSUNTO>.md` curto: por hipótese ou defeito, confirmado, refutado ou inconclusivo, com evidência, causa, impacto, teste e limites.
5. Na memória, cada frente edita só `BUG_HISTORY`, `EXPERIMENTS` e `API_HEALTH`, com o que for dela. A integração cuida de `PROJECT_STATE`, `ROADMAP`, `ARCHITECTURE`, `HANDOFF` e deste documento.
6. O repositório é público: nada de diagnósticos, valores ou horas das operações do Kauan.
