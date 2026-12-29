# Estado atual

Atualizado em 29/12/2026. É o único documento que diz o que vale **agora**. Se algo aqui divergir do GitHub, vale o GitHub.

## Palavras usadas aqui

| Termo | Significa |
|---|---|
| Planejado | Só escrito no roadmap |
| Implementado | O código existe em uma branch |
| Testado | A suíte completa do Windows passou naquele commit |
| Experimental | Só mede ou compara. Não influencia compras nem vendas |
| Aguardando revisão | Falta uma revisão independente |
| Aguardando autorização | Revisado. Falta o Kauan |
| Publicado | Está na `main` e no canal de atualização |
| Instalado | O Kauan confirmou que está usando |

## Versões

| Build | Motor | Situação |
|---|---|---|
| **526** | V7.4 | **Publicada** em 28/12/2026. `main` em `c0e001a`, [PR 27](https://github.com/ozkauan/bnb-intelligence-agent/pull/27), [publicação](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52232026241). **Instalada**, confirmado pelo Kauan em 28/12/2026 |
| 525 | V7.4 | Substituída pela 526. [PR 25](https://github.com/ozkauan/bnb-intelligence-agent/pull/25), `0120187` |

- A 525 trouxe só Portfólio e cartão de PnL. O motor é o mesmo da 524. A revisão independente dela foi feita pelo Claude, a pedido do Kauan, e não pelo ChatGPT.
- Ainda **não confirmado** pelo Kauan: se saldo, posições e horas de validação foram preservados na passagem da 525 para a 526. Nenhuma build concluiu as 72 horas seguidas até agora. **Não interrompa a contagem em andamento.** Ver [VALIDATION](VALIDATION.md).
- O que cada versão trouxe está em [BUILDS](BUILDS.md).

## Rodada estrutural

Pedida pelo Kauan em 27/12/2026 e **encerrada com a publicação da 526**. Motor, estratégias, stops, alvos, critérios e a entrada de US$ 5 não mudaram, e o J7 segue desconectado.

| Frente | Conteúdo | PR | Situação |
|---|---|---|---|
| A, prioridade máxima | Histórico permanente, marcadores de versão, continuidade da validação, tela e exportações. Define os contratos de dados | [23](https://github.com/ozkauan/bnb-intelligence-agent/pull/23) | Publicada na 526, até `e235f87`. Nunca usada em atualização real |
| B, prioridade máxima | Cotações congeladas ou divergentes e proteção das saídas, só em Shadow | [24](https://github.com/ozkauan/bnb-intelligence-agent/pull/24) | Publicada na 526 (`9bae264`). Experimental e desligada por padrão. Nunca rodou com a rede real no programa |
| C, prioridade alta | Auditoria das rejeições, comparação de versões, relatório de evolução e capacidade de entrada | [18](https://github.com/ozkauan/bnb-intelligence-agent/pull/18) | Publicada na 526 (`2b79b3d`). As consultas a mais vêm desligadas. Regras de rejeição R3. Nunca rodou com fontes reais |
| D, prioridade alta | Esta memória | [20](https://github.com/ozkauan/bnb-intelligence-agent/pull/20) | Publicada com a 526. Só documentos |

O ChatGPT fez quatro auditorias. A última aprovou o PR 27, com a correção `e235f87`. O Kauan autorizou a publicação em 28/12/2026. As evidências estão em [REVISAO-526](../../REVISAO-526.md) e [REVISAO-RODADA-ESTRUTURAL](../../REVISAO-RODADA-ESTRUTURAL.md). Os PRs 23, 18, 24, 20 e 26 foram encerrados sem merge, porque o conteúdo saiu pelo 27.

## Rodada P0

Iniciada pelo Kauan em 28/12/2026, sobre a 526: segurança on-chain, prevenção de rug pulls e base de dados para aprendizado. **Tudo só mede.** Consultas novas vêm desligadas, nada influencia compras ou vendas, e não há número de build. Estão autorizados código, testes e integração em branches. **Não** estão autorizados merge, publicação nem instalação.

| Frente | Conteúdo | Situação |
|---|---|---|
| Integração final | Junta tudo, com testes conjuntos. Relatório em [REVISAO-RODADA-P0](../../REVISAO-RODADA-P0.md) | [PR 34](https://github.com/ozkauan/bnb-intelligence-agent/pull/34), aguardando revisão |
| Contratos e plano | Formatos comuns ([CONTRACTS](CONTRACTS.md)), [plano da nuvem](CLOUD.md) e memória | [PR 29](https://github.com/ozkauan/bnb-intelligence-agent/pull/29), aguardando revisão |
| A | Prevenção de rug pulls | [PR 31](https://github.com/ozkauan/bnb-intelligence-agent/pull/31), aguardando revisão |
| B | Inteligência on-chain | [PR 33](https://github.com/ozkauan/bnb-intelligence-agent/pull/33), aguardando revisão |
| C | RPC, horários, cotações e cobertura do Shadow | [PR 32](https://github.com/ozkauan/bnb-intelligence-agent/pull/32), aguardando revisão |
| D | Base de dados para aprendizado, sem treino | [PR 30](https://github.com/ozkauan/bnb-intelligence-agent/pull/30), aguardando revisão |

A primeira revisão independente, sobre `0fcc758`, não autorizou a publicação. As correções de 29/12/2026 estão nos mesmos PRs, com o resultado de cada apontamento na [seção 13 do relatório](../../REVISAO-RODADA-P0.md#13-rodada-corretiva-de-29122026). A segunda revisão, sobre `0f8dce9`, aceitou essas correções e deixou cinco pontos, corrigidos no PR 34 e respondidos na [seção 14](../../REVISAO-RODADA-P0.md#14-segunda-revisão-independente-de-29122026). Falta a nova revisão.

Se for aprovada, entra por **um** merge do PR 34, e os outros são encerrados sem merge. Falta dar o número da build.

## Outros pull requests abertos

Todos experimentais e fora da rodada. Partem da branch antiga de integração e precisam trazer a `main` antes de qualquer junção.

| PR | Conteúdo | Situação |
|---|---|---|
| [16](https://github.com/ozkauan/bnb-intelligence-agent/pull/16) | Laboratório de custos e tamanho da entrada | Testado, aguardando revisão |
| [19](https://github.com/ozkauan/bnb-intelligence-agent/pull/19) | Laboratório de risco, com Monte Carlo. Contém o 16 | Testado, aguardando revisão |
| [17](https://github.com/ozkauan/bnb-intelligence-agent/pull/17) | Tokens concorrentes e imitadores | Testado, aguardando revisão |
| [22](https://github.com/ozkauan/bnb-intelligence-agent/pull/22) | Laboratório de posições vencedoras, sobre o 16 | Testado, aguardando revisão. Resultado inconclusivo |
| [21](https://github.com/ozkauan/bnb-intelligence-agent/pull/21) | Teste conjunto dos PRs 16 a 19 | Só teste, **não mesclar** |
| [9](https://github.com/ozkauan/bnb-intelligence-agent/pull/9), [10](https://github.com/ozkauan/bnb-intelligence-agent/pull/10), [11](https://github.com/ozkauan/bnb-intelligence-agent/pull/11), [12](https://github.com/ozkauan/bnb-intelligence-agent/pull/12), [13](https://github.com/ozkauan/bnb-intelligence-agent/pull/13), [14](https://github.com/ozkauan/bnb-intelligence-agent/pull/14) | Partes da 524 | Já publicadas dentro dela. Podem ser fechados |

No PR 21, sobre a 524, as decisões do motor ficaram idênticas. A ordem mais simples de junção é 16, 19, 17 e 18.

## Decisões abertas

| Decisão | De quem | O que falta |
|---|---|---|
| Publicar a rodada P0 | Kauan | Nova revisão independente do PR 34, depois das correções |
| Ligar os estudos de cadeia na rede real | Kauan | Publicação e acompanhamento das primeiras horas |
| Criar uma conta gratuita na NodeReal para a origem do BNB | Kauan | Nada foi criado |
| Ligar `StrictBlocks` | Kauan | Muda a rapidez da prova de pool vazio. Exige coorte nova |
| Publicar os PRs 16, 17, 19 e 22 | Kauan | Revisão independente |
| Usar a leitura da BNB Chain em vendas | Kauan | Ligar o estudo da frente B e juntar dados reais. Seria motor novo |
| Usar uma conta do J7 em um primeiro teste real | Kauan | Autorização. Ver [ROADMAP](../../ROADMAP.md#propostas-futuras), P8 |
| Reescrever o histórico público dos commits | Kauan | Avaliação da exposição. Ver observação 3 |

## Observações da auditoria

Feitas pelo ChatGPT na aprovação da 524 e registradas a pedido do Kauan em 27/12/2026. A terceira segue aberta.

| # | Observação | Próximo passo |
|---|---|---|
| 1 | No `QuoteLedger`, uma cotação de queda continuou incerta por 60 s. **Os 30 s não são um teto garantido** | **Confirmada** no PR 24, até 300 s em teste. Sem correção no motor. Falta decidir uma versão futura |
| 2 | Relatórios automáticos posteriores ao instante de referência podem entrar no ZIP da exportação completa | **Corrigida na 526**. A lista de relatórios é fixada no instante do corte |
| 3 | Dados das operações podem continuar expostos no histórico público dos commits, mesmo com os relatórios limpos | Avaliar a exposição e levar as opções ao Kauan. Reescrever o histórico exige autorização |

## O que ainda não foi provado

- 72 horas seguidas de uso real em qualquer build.
- Comportamento da 524, da 525 e da 526 com as fontes reais por tempo longo. Os testes usam servidor simulado.
- A sincronização automática do relógio do Windows. Na publicação da 524 a hora foi acertada, e a sincronização automática ficou pendente.
- Rentabilidade. A amostra é pequena demais para qualquer conclusão.
