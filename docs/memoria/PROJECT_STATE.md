# Estado atual

Atualizado em 27/12/2026. É o único documento que diz o que vale **agora**. Se algo aqui divergir do GitHub, vale o GitHub.

## Versões

| | Build | Motor | Referência |
|---|---|---|---|
| Publicada, em uso | **521** | V7.3 | `main` em `1256e5a` |
| Em revisão, não publicada | **524** (reúne 522, 523 e 524) | V7.4 | [PR 15](https://github.com/ozkauan/bnb-intelligence-agent/pull/15), código em `a4c3482` |

- A 521 está no teste de 72 horas, ainda **não concluído**. Publicar outra versão recomeça a contagem.
- **A revisão do ChatGPT aprovou a 524 com ressalvas** em 27/12/2026, só em simulação, para substituir a 521 e recomeçar as 72 horas. O Kauan pediu a publicação **só do PR 15**, sem os experimentos, depois de duas condições: a última verificação do Windows aprovada e a confirmação do Kauan de que exportou o diagnóstico, fez cópia de segurança, fechou a 521 e acertou o relógio. As ressalvas estão em [observações da auditoria](#observações-da-auditoria). Os motivos da troca estão em [REVISAO-INTEGRACAO](../../REVISAO-INTEGRACAO.md), seções 8 e 11.
- **Antes de abrir a 524:** com o programa fechado, acertar a hora do Windows, que estava cerca de 3 minutos atrasada durante a 521. Não acertar com a validação em andamento.
- As 522, 523 e 524 sairiam juntas, com o número 524.

## Pull requests abertos

O PR 15 já foi revisado. Os outros esperam a revisão do ChatGPT e a autorização do Kauan, e não entram na publicação da 524.

| PR | Conteúdo | Base | Situação |
|---|---|---|---|
| [15](https://github.com/ozkauan/bnb-intelligence-agent/pull/15) | Integração 522, 523 e 524 | `main` | É o que seria publicado. O código passou na [suíte do Windows](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52147065465): 102 grupos, nenhuma falha. Depois dele só mudaram relatórios (`3b1645f`) |
| [13](https://github.com/ozkauan/bnb-intelligence-agent/pull/13), [9](https://github.com/ozkauan/bnb-intelligence-agent/pull/9), [10](https://github.com/ozkauan/bnb-intelligence-agent/pull/10), [11](https://github.com/ozkauan/bnb-intelligence-agent/pull/11), [12](https://github.com/ozkauan/bnb-intelligence-agent/pull/12), [14](https://github.com/ozkauan/bnb-intelligence-agent/pull/14) | Partes da integração | Em pilha | Já contidos no PR 15. Servem para leitura |
| [16](https://github.com/ozkauan/bnb-intelligence-agent/pull/16) | Laboratório de custos e tamanho da entrada | PR 15 | Experimental, suíte passou |
| [19](https://github.com/ozkauan/bnb-intelligence-agent/pull/19) | Laboratório de risco, com Monte Carlo | PR 16 | Experimental, suíte passou |
| [17](https://github.com/ozkauan/bnb-intelligence-agent/pull/17) | Tokens concorrentes e imitadores | PR 15 | Experimental, suíte passou |
| [18](https://github.com/ozkauan/bnb-intelligence-agent/pull/18) | Qualidade das rejeições no Shadow | PR 15 | Experimental, regras R2. Os quatro pontos da última revisão foram corrigidos em `006b09d`, suíte passou |
| [22](https://github.com/ozkauan/bnb-intelligence-agent/pull/22) | Laboratório de posições vencedoras | PR 16 | Experimental, suíte passou. Resultado inconclusivo |
| [23](https://github.com/ozkauan/bnb-intelligence-agent/pull/23) | Diagnósticos incrementais e resumo sem IA | PR 15 | Suíte passou (`614e581`). Independente da 524. A 521 não gera novidades |
| [21](https://github.com/ozkauan/bnb-intelligence-agent/pull/21) | PRs 16 a 19 juntos sobre o PR 15 | PR 15 | **Só teste, não mesclar.** Já traz as correções do PR 15 |
| [24](https://github.com/ozkauan/bnb-intelligence-agent/pull/24) | Proteção das saídas: medição e simulador | PR 15 | Independente da 524. O estudo ao vivo vem desligado e nunca rodou com a rede real |
| [20](https://github.com/ozkauan/bnb-intelligence-agent/pull/20) | Esta memória e as propostas do roadmap | PR 15 | Só documentos |

Os PRs 16 a 19 foram testados juntos no PR 21: as decisões do motor ficaram idênticas às do PR 15. A ordem mais simples de junção é 16, 19, 17 e 18. O 19 já contém o 16. O PR 22 conflita com o 19 em três linhas (abas, capturas de tela e registro dos testes), e as duas partes ficam. Os PRs 22, 23 e 24 **não foram testados junto com os outros**.

## Frentes em andamento

Pedidas pelo Kauan em 27/12/2026, nesta ordem de prioridade.

| Prioridade | Frente | Situação |
|---|---|---|
| 1 | A: auditoria da terceira operação da 521 e conclusão sobre publicar a 524 | Concluída. Dois defeitos impeditivos corrigidos, nenhuma regressão na terceira operação. Revisada pelo ChatGPT |
| 2 | B: proteção das saídas quando a cotação é incerta | PR 24, aguarda revisão. Nenhuma venda mudou |
| 3 | D: quatro correções no PR 18 | Corrigidas, aguardam revisão |
| 4 | F: esta memória | Criada em 27/12/2026 |
| 5 | C: gestão de posições vencedoras | PR 22, **inconclusivo**. Fica a saída atual |
| 6 | E: integração dos PRs 16 a 19 | PR 21, já com as correções do PR 15 (`a4c3482`). Falta a rodada final no Windows |
| 6 | G: diagnósticos incrementais | PR 23, aguarda revisão |
| 7 | H: propostas futuras | Registradas no [ROADMAP](../../ROADMAP.md#propostas-futuras) |

## Decisões abertas

| Decisão | De quem | O que falta |
|---|---|---|
| Publicar a 524 e recomeçar as 72 horas | Kauan | Aprovado com condições. Falta a confirmação do Kauan |
| Publicar os PRs 16 a 19 | Kauan | Ficam fora da 524. Falta a revisão das correções e o teste conjunto final |
| Retirar horários, valores e sessão dos relatórios, antes de publicar a 524 | Decidido em 27/12/2026 | Feito nos PRs 15 a 19. As versões antigas continuam no histórico do Git |
| Ligar o estudo ao vivo das saídas | Kauan | Publicar a 524 antes. Mudar a venda seria outra versão, com autorização própria |
| Usar uma conta do J7 em um primeiro teste real | Kauan | Autorização. Ver [ROADMAP](../../ROADMAP.md#propostas-futuras), P8 |

## Observações da auditoria

Feitas pelo ChatGPT na aprovação da 524 e registradas a pedido do Kauan em 27/12/2026. Nenhuma foi investigada ainda.

| # | Observação | Próximo passo |
|---|---|---|
| 1 | No `QuoteLedger`, uma cotação de queda continuou incerta por 60 s. **Os 30 s não são um teto garantido** | Prioridade no PR 24, primeiro sem alterar as decisões do motor |
| 2 | Relatórios automáticos posteriores ao instante de referência podem entrar no ZIP da exportação completa | Verificar se acontece e, se sim, cortar no mesmo instante |
| 3 | Dados das operações podem continuar expostos no histórico público dos commits, mesmo com os relatórios limpos | Avaliar a exposição e levar as opções ao Kauan. Reescrever o histórico exige autorização |

## O que ainda não foi provado

- 72 horas seguidas de uso real em qualquer build.
- Comportamento da 524 com as fontes reais. Os testes usam servidor simulado.
- Acertar a hora do Windows com o programa aberto. Por isso o acerto deve ser feito com ele fechado.
- Compatibilidade da 524 com a pasta de dados real. Foi testada com uma pasta fictícia gravada pela 521.
- Rentabilidade. A amostra é pequena demais para qualquer conclusão.
