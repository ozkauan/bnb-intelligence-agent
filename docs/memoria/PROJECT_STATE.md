# Estado atual

Atualizado em 28/12/2026. É o único documento que diz o que vale **agora**. Se algo aqui divergir do GitHub, vale o GitHub.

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
| **525** | V7.4 | **Publicada e instalada.** `main` em `0120187`, [PR 25](https://github.com/ozkauan/bnb-intelligence-agent/pull/25), [publicação](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52168102212) concluída em 27/12/2026. O Kauan confirmou o uso no mesmo dia |
| 526 | V7.4 | **Aguardando autorização.** Não publicada nem instalada. Ver [candidata 526](#candidata-526) |

- A 525 trouxe só Portfólio e cartão de PnL. O motor é o mesmo da 524. A revisão independente dela foi feita pelo Claude, a pedido do Kauan, e não pelo ChatGPT.
- A validação de 72 horas recomeçou na 525, pela regra publicada. **Não a interrompa.** Nenhuma build a concluiu até agora. Ver [VALIDATION](VALIDATION.md).
- O que cada versão trouxe está em [BUILDS](BUILDS.md).

## Rodada estrutural

Pedida pelo Kauan em 27/12/2026. Autoriza branches, PRs e testes. **Não autoriza merge, publicação, instalação nem mudança na aplicação em uso.** Motor, estratégias, stops, alvos, critérios e a entrada de US$ 5 não mudam, e o J7 fica desconectado.

| Frente | Conteúdo | PR | Situação |
|---|---|---|---|
| A, prioridade máxima | Histórico permanente, marcadores de versão, continuidade da validação, tela e exportações. Define os contratos de dados | [23](https://github.com/ozkauan/bnb-intelligence-agent/pull/23) | Aprovada pelo ChatGPT em `10c7be2`. A correção `e235f87` ainda não foi revisada. Dentro da candidata 526. Nunca usada em atualização real |
| B, prioridade máxima | Cotações congeladas ou divergentes e proteção das saídas, só em Shadow | [24](https://github.com/ozkauan/bnb-intelligence-agent/pull/24) | Testada em `9bae264`, aprovada pelo ChatGPT, dentro da candidata 526. Experimental e desligada por padrão. Nunca rodou com a rede real no programa |
| C, prioridade alta | Auditoria das rejeições, comparação de versões, relatório de evolução e capacidade de entrada | [18](https://github.com/ozkauan/bnb-intelligence-agent/pull/18) | Testada em `2b79b3d`, sobre o PR 23, aprovada pelo ChatGPT, dentro da candidata 526. As consultas a mais vêm desligadas. Regras de rejeição R3. Nunca rodou com fontes reais |
| D, prioridade alta | Esta memória | [20](https://github.com/ozkauan/bnb-intelligence-agent/pull/20) | Dentro da candidata 526. Só documentos |

As quatro juntas estão no [PR 26](https://github.com/ozkauan/bnb-intelligence-agent/pull/26), só para teste, **não mesclar**. Candidato: `f06ad6b`. As decisões do motor são idênticas às da 525 (84.076 linhas). A suíte completa do Windows passou nesse commit (298.204 verificações). O relatório para a revisão independente é o [REVISAO-RODADA-ESTRUTURAL](../../REVISAO-RODADA-ESTRUTURAL.md).

O ChatGPT fez três auditorias. A terceira, em 28/12/2026, **aprovou tecnicamente** o commit `f06ad6b`. Aprovação técnica não autoriza publicar.

## Candidata 526

Reúne os PRs 23, 18, 24 e 20 em uma branch própria, `claude/build-526`, para um único merge. No programa, difere de `f06ad6b` no número e na correção `e235f87`, que o ChatGPT ainda não revisou. Evidências, publicação sem versão parcial, atualização e volta à 525 estão em [REVISAO-526](../../REVISAO-526.md). **Faltam essa conferência e a autorização explícita do Kauan.** Os PRs separados não devem ser mesclados.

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
| Publicar a 526, e quando | Kauan | Autorização explícita |
| Publicar os PRs 16, 17, 19 e 22 | Kauan | Revisão independente |
| Usar a leitura da BNB Chain em vendas | Kauan | Ligar o estudo da frente B e juntar dados reais. Seria motor novo |
| Usar uma conta do J7 em um primeiro teste real | Kauan | Autorização. Ver [ROADMAP](../../ROADMAP.md#propostas-futuras), P8 |
| Reescrever o histórico público dos commits | Kauan | Avaliação da exposição. Ver observação 3 |

## Observações da auditoria

Feitas pelo ChatGPT na aprovação da 524 e registradas a pedido do Kauan em 27/12/2026. A terceira segue aberta.

| # | Observação | Próximo passo |
|---|---|---|
| 1 | No `QuoteLedger`, uma cotação de queda continuou incerta por 60 s. **Os 30 s não são um teto garantido** | **Confirmada** no PR 24, até 300 s em teste. Sem correção no motor. Falta decidir uma versão futura |
| 2 | Relatórios automáticos posteriores ao instante de referência podem entrar no ZIP da exportação completa | **Corrigida na candidata 526**, não publicada. A lista de relatórios é fixada no instante do corte |
| 3 | Dados das operações podem continuar expostos no histórico público dos commits, mesmo com os relatórios limpos | Avaliar a exposição e levar as opções ao Kauan. Reescrever o histórico exige autorização |

## O que ainda não foi provado

- 72 horas seguidas de uso real em qualquer build.
- Comportamento da 524 e da 525 com as fontes reais por tempo longo. Os testes usam servidor simulado.
- A sincronização automática do relógio do Windows. Na publicação da 524 a hora foi acertada, e a sincronização automática ficou pendente.
- Rentabilidade. A amostra é pequena demais para qualquer conclusão.
