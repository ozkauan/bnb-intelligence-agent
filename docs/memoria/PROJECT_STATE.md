# Estado atual

Atualizado em 27/12/2026. É o único documento que diz o que vale **agora**. Se algo aqui divergir do GitHub, vale o GitHub.

## Versões

| | Build | Motor | Referência |
|---|---|---|---|
| Publicada, em uso | **521** | V7.3 | `main` em `1256e5a` |
| Em revisão, não publicada | **524** (reúne 522, 523 e 524) | V7.4 | [PR 15](https://github.com/ozkauan/bnb-intelligence-agent/pull/15), código em `df42f7b` |

- A 521 está no teste de 72 horas, ainda **não concluído**. Publicar outra versão recomeça a contagem.
- **Nenhuma publicação está autorizada.** A recomendação atual é trocar a 521 pela 524 e fazer as 72 horas completas nela. Os motivos estão em [REVISAO-INTEGRACAO](../../REVISAO-INTEGRACAO.md), seção 8. A decisão é do Kauan.
- As 522, 523 e 524 sairiam juntas, com o número 524.

## Pull requests abertos

Todos esperam a revisão do ChatGPT e a autorização do Kauan.

| PR | Conteúdo | Base | Situação |
|---|---|---|---|
| [15](https://github.com/ozkauan/bnb-intelligence-agent/pull/15) | Integração 522, 523 e 524 | `main` | Suíte do Windows passou. É o que seria publicado |
| [13](https://github.com/ozkauan/bnb-intelligence-agent/pull/13), [9](https://github.com/ozkauan/bnb-intelligence-agent/pull/9), [10](https://github.com/ozkauan/bnb-intelligence-agent/pull/10), [11](https://github.com/ozkauan/bnb-intelligence-agent/pull/11), [12](https://github.com/ozkauan/bnb-intelligence-agent/pull/12), [14](https://github.com/ozkauan/bnb-intelligence-agent/pull/14) | Partes da integração | Em pilha | Já contidos no PR 15. Servem para leitura |
| [16](https://github.com/ozkauan/bnb-intelligence-agent/pull/16) | Laboratório de custos e tamanho da entrada | PR 15 | Experimental, suíte passou |
| [19](https://github.com/ozkauan/bnb-intelligence-agent/pull/19) | Laboratório de risco, com Monte Carlo | PR 16 | Experimental, suíte passou |
| [17](https://github.com/ozkauan/bnb-intelligence-agent/pull/17) | Tokens concorrentes e imitadores | PR 15 | Experimental, suíte passou |
| [18](https://github.com/ozkauan/bnb-intelligence-agent/pull/18) | Qualidade das rejeições no Shadow | PR 15 | Experimental, com correções pedidas na última revisão |
| [20](https://github.com/ozkauan/bnb-intelligence-agent/pull/20) | Esta memória e as propostas do roadmap | PR 15 | Só documentos |

Os PRs 16 a 19 **nunca foram testados juntos**. Uma simulação de merge entre eles mostrou conflitos em `src/66-JanelaLaboratorio.cs`, `tests/Interface.cs` e `tests/Resistencia.cs`.

## Frentes em andamento

Pedidas pelo Kauan em 27/12/2026, nesta ordem de prioridade. Sem resultado registrado até a data deste documento.

| Prioridade | Frente | Situação |
|---|---|---|
| 1 | A: auditoria da terceira operação da 521 e conclusão sobre publicar a 524 | Pendente |
| 2 | B: proteção das saídas quando a cotação é incerta | Pendente, só em simulação |
| 3 | D: quatro correções no PR 18 | Pendente |
| 4 | F: esta memória | Criada em 27/12/2026 |
| 5 | C: gestão de posições vencedoras | Pendente, só em simulação |
| 6 | E: integração dos PRs 16 a 19. G: diagnósticos incrementais | Pendente |
| 7 | H: propostas futuras | Registradas no [ROADMAP](../../ROADMAP.md#propostas-futuras) |

## Decisões abertas

| Decisão | De quem | O que falta |
|---|---|---|
| Publicar a 524 e recomeçar as 72 horas | Kauan | Conclusão da frente A |
| Levar os PRs 16 a 19 na mesma publicação | Kauan | Correções do PR 18 e teste conjunto |
| Retirar horários, valores e sessão dos relatórios, antes de publicar a 524 | Decidido em 27/12/2026 | Aplicar nos PRs 15, 16, 17, 18 e 19 |
| Usar uma conta do J7 em um primeiro teste real | Kauan | Autorização. Ver [ROADMAP](../../ROADMAP.md#propostas-futuras), P8 |

## O que ainda não foi provado

- 72 horas seguidas de uso real em qualquer build.
- Comportamento da 524 com as fontes reais. Os testes usam servidor simulado.
- Compatibilidade da 524 com a pasta de dados real. Foi testada com uma pasta fictícia gravada pela 521.
- Rentabilidade. A amostra é pequena demais para qualquer conclusão.
