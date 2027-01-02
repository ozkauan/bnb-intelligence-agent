# Estado atual

Atualizado em 02/01/2027. É o único documento que diz o que vale **agora**. Se algo aqui divergir do GitHub, vale o GitHub.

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
| **530** | V7.4 | **Publicada** em 02/01/2027 pelo [PR 66](https://github.com/ozkauan/bnb-intelligence-agent/pull/66), `1a28350`. Rodada P2 e novo cartão de PnL. Canal conferido: sai só no formato novo. Ainda não instalada: o Kauan precisa confirmar. [Relatório](../../REVISAO-530.md) |
| **529** | V7.4 | **Publicada** em 31/12/2026 pelo [PR 60](https://github.com/ozkauan/bnb-intelligence-agent/pull/60), `1551b71`. Rodadas P1 e P1.1 e interface ZIKAO. Canal conferido: sai só no formato novo. **É a instalada**, confirmado pelo Kauan em 01/01/2027. [Relatório](../../REVISAO-529.md) |
| 528 | V7.4 | Versão de transição. Continua em `update.json`, para quem tem o atualizador antigo. Publicada em 31/12/2026 pelo [PR 57](https://github.com/ozkauan/bnb-intelligence-agent/pull/57), `6e894f9`. Canal conferido nos dois formatos |
| 527 | V7.4 | Substituída pela 528 no canal. [PR 34](https://github.com/ozkauan/bnb-intelligence-agent/pull/34), `09ec19d`. O Kauan não confirmou a instalação |
| 526 | V7.4 | Substituída pela 527. Instalação confirmada pelo Kauan em 28/12/2026. `c0e001a`, [PR 27](https://github.com/ozkauan/bnb-intelligence-agent/pull/27) |
| 525 | V7.4 | Substituída pela 526. [PR 25](https://github.com/ozkauan/bnb-intelligence-agent/pull/25), `0120187` |

- A 525 trouxe só Portfólio e cartão de PnL. O motor é o mesmo da 524. A revisão independente dela foi feita pelo Claude, a pedido do Kauan, e não pelo ChatGPT.
- Ainda **não confirmado** pelo Kauan: se saldo, posições e horas de validação foram preservados na passagem da 525 para a 526. Nenhuma build concluiu as 72 horas seguidas até agora. **Não interrompa a contagem em andamento.** Ver [VALIDATION](VALIDATION.md).
- O que cada versão trouxe está em [BUILDS](BUILDS.md).

## Rodada estrutural

Encerrada com a publicação da 526: histórico permanente e continuidade da validação (PR 23), proteção das saídas em Shadow (PR 24), auditoria das rejeições e comparação de versões (PR 18) e esta memória (PR 20). O motor não mudou. As consultas a mais vêm desligadas e nunca rodaram na rede real. Os PRs foram encerrados sem merge, porque o conteúdo saiu pelo 27. Evidências em [REVISAO-526](../../REVISAO-526.md) e [REVISAO-RODADA-ESTRUTURAL](../../REVISAO-RODADA-ESTRUTURAL.md).

## Rodada P0

Encerrada com a publicação da 527, pelo [PR 34](https://github.com/ozkauan/bnb-intelligence-agent/pull/34): segurança on-chain, prevenção de rug pulls, RPC e base para aprendizado. **Tudo só mede.** Os PRs 29 a 33 foram encerrados sem merge. [Relatório](../../REVISAO-RODADA-P0.md).

**Ligada por padrão:** só a coleta passiva para aprendizado, sem consulta à rede. **Desligadas:** todas as consultas novas e `StrictBlocks`. A ativação gradual está em [REVISAO-527](../../REVISAO-527.md#7-como-ligar-os-estudos-aos-poucos). **Nenhuma consulta nova rodou ainda com a rede real.**

## Rodada de infraestrutura

Autorizada pelo Kauan em 29/12/2026: itens D1, D2 e D3 do [roadmap](../../ROADMAP.md#depois-da-527). **Implementada e testada no Windows (commit `10f391a`), já com os três apontamentos da revisão independente corrigidos.** O Claude revisou e aprovou tecnicamente em 31/12/2026, no lugar do ChatGPT. **Publicada na 528 em 31/12/2026, com autorização do Kauan** e mais uma correção na exportação. Motor, coorte, parâmetros e decisões não mudaram.

| Frente | Conteúdo | PR |
|---|---|---|
| Integração | Tudo junto, com os testes finais. [Relatório](../../REVISAO-INFRAESTRUTURA.md) | [37](https://github.com/ozkauan/bnb-intelligence-agent/pull/37). Saiu pelo [57](https://github.com/ozkauan/bnb-intelligence-agent/pull/57). Os PRs 35, 36 e 37 foram encerrados sem merge |
| A (D3) | Atualizador 2, com código de até 16 MiB, e o canal em dois formatos | [35](https://github.com/ozkauan/bnb-intelligence-agent/pull/35) |
| B e C (D1 e D2) | Cortes temporais e integridade da pasta exportada | [36](https://github.com/ozkauan/bnb-intelligence-agent/pull/36) |

A 528 é a versão de transição: leva o atualizador novo a quem tem o antigo. **A partir da próxima, o código pode passar de 2 MiB**, mas só chega a quem confirmar a troca do atualizador em Configurações. Como a 529 só sai no canal novo e está instalada, o computador do Kauan já aceita versões maiores.

## Rodada P1

Autorizada pelo Kauan em 30/12/2026: confiabilidade, três redes e inteligência experimental. **Implementada e integrada no [PR 46](https://github.com/ozkauan/bnb-intelligence-agent/pull/46), revisada e aprovada tecnicamente pelo Claude em 31/12, no lugar do ChatGPT. Publicada na 529.** As 13 opções vêm desligadas. Decisões idênticas às da 527, e o hash da decisão não mudou. Nada rodou na rede real.

| Frente | Conteúdo | PR |
|---|---|---|
| H, integração | Tudo junto e testes conjuntos. [Relatório](../../REVISAO-RODADA-P1.md) | [46](https://github.com/ozkauan/bnb-intelligence-agent/pull/46), a integração |
| Base | [CONTRACTS-P1](CONTRACTS-P1.md) | [38](https://github.com/ozkauan/bnb-intelligence-agent/pull/38) |
| A a G | [Cotações](../../REVISAO-P1-COTACOES-SAIDAS.md), [scanner](../../REVISAO-P1-SCANNER.md), [operações](../../REVISAO-P1-OPERACOES.md), [execução](../../REVISAO-P1-EXECUCAO.md), [redes](../../REVISAO-P1-REDES.md), [forense](../../REVISAO-P1-FORENSE.md) e [modelos](../../REVISAO-P1-APRENDIZADO.md) | 42, 40, 45, 39, 44, 41 e 43 |

**O código passa de 2 MiB**, então a 529 só chega a quem trocar o atualizador em Configurações.

## Rodada P1.1

Pedida pelo Kauan em 30/12/2026: confiabilidade operacional e integridade financeira. **Implementada e integrada no [PR 47](https://github.com/ozkauan/bnb-intelligence-agent/pull/47), sobre o PR 46, revisada e aprovada tecnicamente pelo Claude em 31/12, no lugar do ChatGPT. Publicada na 529.** [Relatório único](../../REVISAO-RODADA-P11.md).

| Frente | Conteúdo | PR |
|---|---|---|
| F, integração | Tudo junto e testes conjuntos | 47 |
| A | [Integridade financeira](../../REVISAO-P11-INTEGRIDADE.md), sempre ativa | 49 e 55 |
| B e C | [Saídas](../../REVISAO-P11-SAIDAS.md) e [scanner](../../REVISAO-P11-SCANNER.md), **desligados** (`filas_saida` e `scanner_corrigido`) | 48, 53, 52 e 56 |
| D e E | [Custos](../../REVISAO-P11-CUSTOS.md) e [prontidão](../../REVISAO-P11-PRONTIDAO.md) | 50, 54 e 51 |

Com as opções desligadas, decisões idênticas às da 527 e a mesma coorte. O hash da decisão mudou, com prova registrada. Ligar uma opção abre outra coorte. Nada rodou na rede real. Os laboratórios 43 a 47 do Duet foram conferidos em C#: [resultado](../../REVISAO-RODADA-P11.md#6-laboratórios-43-a-47-do-duet).

## Interface ZIKAO

Pedida pelo Kauan em 31/12/2026. Reformulação visual de todas as telas, sobre o PR 47, no [PR 59](https://github.com/ozkauan/bnb-intelligence-agent/pull/59). Revisada pelo Claude e aprovada visualmente pelo Kauan em 31/12. Publicada na 529. Decisões idênticas às da base e mesma coorte: [relatório](../../REVISAO-ZIKAO.md).

Os PRs 38 a 47, 58 e 59 foram encerrados sem merge, porque o conteúdo saiu inteiro pelo PR 60.

## Rodada P2

Pedida pelo Kauan em 31/12/2026: BNB, Solana e Ethereum operando ao mesmo tempo em Paper Mode. **Publicada na 530, pelo [PR 66](https://github.com/ozkauan/bnb-intelligence-agent/pull/66).** Em 01/01/2027 o Kauan enviou o documento completo da rodada e pediu para não publicar antes das novas mudanças, de outra revisão e de seis horas com dados reais. As três coisas foram feitas: o código de `5e468a1` foi aprovado tecnicamente por uma revisão independente do Claude, e as seis horas terminaram em 02/01/2027 sem interrupção. Solana e Ethereum vêm desligadas. O motor da BNB não mudou: decisões idênticas às da 529. [Relatório](../../REVISAO-RODADA-P2.md).

| Frente | Conteúdo |
|---|---|
| A | Ciclo, carteiras, custos e tela Redes, e a integração |
| B e C | [Scanner](../../REVISAO-P2-SCANNER.md) e [auditoria de segurança](../../REVISAO-P2-SEGURANCA.md) |
| D | [Análise pós-operação e relatórios](../../REVISAO-P2-ANALISE.md), nas três redes |
| E (P2.1) | [Hipóteses em Shadow](../../REVISAO-P2-HIPOTESES.md), desligadas |

## Novo cartão de PnL

Pedido pelo Kauan em 02/01/2027, para sair junto com a rodada P2 na build 530. **Revisado pelo Claude, no lugar do ChatGPT, e aprovado visualmente pelo Kauan no mesmo dia. Publicada na 530.** Feito no [PR 67](https://github.com/ozkauan/bnb-intelligence-agent/pull/67), sobre o PR 66, e entra nele. Só a camada visual muda: decisões idênticas às da 529 e mesmo hash da decisão. [Relatório](../../REVISAO-530-CARTAO.md).

## Outros pull requests abertos

Todos experimentais e fora da rodada. Partem da branch antiga de integração e precisam trazer a `main` antes de qualquer junção.

| PR | Conteúdo | Situação |
|---|---|---|
| [16](https://github.com/ozkauan/bnb-intelligence-agent/pull/16) | Laboratório de custos e tamanho da entrada | Testado, aguardando revisão |
| [19](https://github.com/ozkauan/bnb-intelligence-agent/pull/19) | Laboratório de risco, com Monte Carlo. Contém o 16 | Testado, aguardando revisão |
| [17](https://github.com/ozkauan/bnb-intelligence-agent/pull/17) | Tokens concorrentes e imitadores | Testado, aguardando revisão |
| [22](https://github.com/ozkauan/bnb-intelligence-agent/pull/22) | Laboratório de posições vencedoras, sobre o 16 | Testado, aguardando revisão. Resultado inconclusivo |
| [21](https://github.com/ozkauan/bnb-intelligence-agent/pull/21) | Teste conjunto dos PRs 16 a 19 | Só teste, **não mesclar** |

No PR 21, sobre a 524, as decisões do motor ficaram idênticas. A ordem mais simples de junção é 16, 19, 17 e 18.

## Decisões abertas

| Decisão | De quem | O que falta |
|---|---|---|
| Ligar `relogio_protegido`, que corrige o atraso das saídas quando o relógio do Windows volta | Kauan | Pronto na P2, desligado. Ligado, é outra coorte. Ver [BUG_HISTORY](BUG_HISTORY.md) |
| Instalar a 530 | Kauan | Confirmar a build, o saldo, as posições e as horas de validação. [Passos](../../REVISAO-530.md#4-como-atualizar) |
| Conferir a passagem para a 529 | Kauan | Dizer se saldo, posições e horas de validação foram preservados. [Lista](../../REVISAO-529.md#6-o-que-conferir-depois-de-abrir) |
| Ligar `filas_saida` e `scanner_corrigido` | Kauan | Prontos na P1.1. Cada combinação é uma coorte |
| Aprovar os limites da prontidão e registrar a primeira janela | Kauan | Os marcados como proposta não têm base em dados do projeto |
| Rodada depois da P1 | Kauan | D4 a D6, em [depois da 527](../../ROADMAP.md#depois-da-527) |
| Ligar os estudos na rede real | Kauan | Instalar a versão e seguir a ativação gradual de cada relatório |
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
- Comportamento das builds 524 a 530 com as fontes reais por tempo longo. Os testes usam servidor simulado.
- A sincronização automática do relógio do Windows. Na publicação da 524 a hora foi acertada, e a sincronização automática ficou pendente.
- Rentabilidade. A amostra é pequena demais para qualquer conclusão.
