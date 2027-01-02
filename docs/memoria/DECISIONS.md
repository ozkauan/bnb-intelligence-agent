# Decisões

Atualizado em 02/01/2027. Uma linha por decisão em vigor. Para mudar uma delas, corrija a linha, com data e motivo.

## Do projeto

Tomadas pelo Kauan. Só ele muda.

| # | Decisão | Motivo |
|---|---|---|
| K1 | Só paper trading, inclusive em toda etapa planejada | O objetivo é medir vantagem, não operar |
| K2 | Nada vai para a `main` nem é publicado sem autorização explícita | O merge publica para os usuários |
| K3 | Cada versão passa por revisão independente antes de publicar | As revisões encontraram defeitos reais que os testes não mostravam |
| K4 | Uma leitura do RPC **não** desfaz a reprovação da GoPlus pelo criador (27/12/2026) | Na dúvida, o bloqueio fica. Os casos são medidos no Shadow |
| K5 | Quarentena e regras novas de entrada entram juntas na 522 | Troca a coorte uma vez só |
| K6 | J7 real e envio externo de dados ficam desligados | Exigem conta, credencial e autorização |
| K7 | Preferir fontes gratuitas e avisar antes de qualquer custo | |
| K8 | O laboratório pode sugerir, nunca aplicar | Nenhuma estratégia muda sozinha |
| K9 | Nenhum modelo de IA altera regras de risco ou autoriza operações (27/12/2026) | Vale também para integrações futuras |
| K11 | A validação tem dois indicadores separados: 72 h de observação somada por coorte e 72 h de estabilidade seguida (27/12/2026) | Fechar o computador não apaga o que foi observado, e a soma não prova estabilidade |
| K10 | Gas de US$ 0,005 é só hipótese de sensibilidade | Falta comparar com transações reais equivalentes |
| K12 | Relatórios públicos ficam sem horários, valores e sessão das operações (27/12/2026) | O repositório é público. O detalhe fica nos arquivos do projeto, com o Kauan. As versões antigas continuam no histórico do Git |
| K13 | **Histórico, trocada pela K14:** a entrada na Ethereum era de US$ 5, igual às outras redes (31/12/2026, P2) | Foram oferecidos US$ 25, para o gas pesar menos |
| K14 | A Ethereum opera com carteira nova de US$ 1.500, entrada de US$ 25, exposição de US$ 75 e perda diária de US$ 50. US$ 5 sobre US$ 300 continua só como controle em Shadow (01/01/2027, P2) | O gas é fixo por ordem. As proporções são as do cenário de US$ 300 |
| K15 | A Solana opera com US$ 300, entrada de US$ 5, exposição de US$ 15 e perda diária de US$ 10. A carteira da BNB não muda (01/01/2027, P2) | |
| K16 | A P2 só pede publicação depois de nova revisão independente e de seis horas com dados reais das três redes juntas (01/01/2027) | A aprovação do commit `9a8ad76` não cobre o que veio depois |

## Técnicas

| # | Decisão | Motivo | Evidência |
|---|---|---|---|
| T1 | WinForms com desenho próprio | O atualizador instalado não aceita WPF nem WebView2 | [UI-REDESIGN](../../UI-REDESIGN.md) |
| T2 | Código em `src/`, reunido em um arquivo só ao publicar | O atualizador aceita um único arquivo, no formato antigo e no novo | PR 5, build 519 |
| T3 | `csc` repetido nos dois workflows | Mexer em `publicar.yml` inicia uma publicação | PR 2 |
| T4 | A cotação tem intervalo de origem, nunca uma hora inventada | O DEX Screener não informa a hora do preço | [REVISAO-522](../../REVISAO-522.md), seção 1 |
| T5 | Cotação de ordem incerta espera até outra leitura decidir. Nos registros, metade esperou até 15 s e 95% até 29 s, com máximo de 56 s. Não há teto garantido: o ChatGPT reproduziu 60 s | Um preço antigo já causou uma venda errada. O custo é um stop mais lento | [REVISAO-OPERACOES-521](../../REVISAO-OPERACOES-521.md) |
| T6 | Perda total só com pool vazio lido em dois nós da BNB Chain | Uma fonte pode repetir dado errado | [REVISAO-518](../../REVISAO-518.md) |
| T7 | Posição em quarentena vale zero nos limites | Pior caso, sem esconder a pendência | [REVISAO-INTEGRACAO](../../REVISAO-INTEGRACAO.md), seção 3 |
| T8 | O Shadow nunca alimenta compras nem saídas | Ele mede, e seus preços não seguem a regra do motor | Build 521 |
| T9 | Laboratório, viabilidade, social e concorrentes só observam | Um sinal só vira regra depois de medido, com coorte nova | [EXPERIMENTS](EXPERIMENTS.md) |
| T10 | Limites de estudos têm versão (S1, E1, R1) | Mudar um limite sem trocar a versão mistura amostras | Builds 522 e 523 |
| T11 | Até a 525, a validação de 72 horas pertence a uma única build. A 526 troca isso por coorte | Outra versão tem outro comportamento | [REVISAO-521](../../REVISAO-521.md), seção 5 |
| T12 | Stop usa resultado líquido | Mede o que sobraria de fato. Os custos aproximam o stop | [STRATEGIES](STRATEGIES.md) |
| T13 | Memória do projeto em Markdown no repositório, com links relativos | Funciona no GitHub, no Obsidian e em qualquer agente, sem dependência | Este conjunto |
| T14 | `CLAUDE.md` só importa `AGENTS.md` | Uma fonte de regras para todos. [Codex](https://learn.chatgpt.com/docs/agent-configuration/agents-md) lê `AGENTS.md`, e o [Claude Code](https://code.claude.com/docs/en/memory) aceita o import | |
| T15 | A hora da rede exige dois servidores de acordo. Diferença até 5 s, ou desconhecida, não muda nada | Um servidor sozinho pode ser o errado | [REVISAO-INTEGRACAO](../../REVISAO-INTEGRACAO.md), seção 11 |
| T17 | Os estudos leem a cadeia por nós, cota e conexões próprios, e só escutam o motor (28/12/2026) | Um estudo que pede demais só pode parar os estudos | [CONTRACTS](CONTRACTS.md) |
| T18 | Agrupar carteiras exige ligação demonstrada: mesma transação, transferência ou financiador comum | Mesmo bloco, valor ou corretora geram falso positivo | [REVISAO-CARTEIRAS](../../REVISAO-CARTEIRAS.md) |
| T19 | Nenhuma classe de risco diz que um token é seguro | Falta de sinal não é prova | [REVISAO-RISCO-RUG](../../REVISAO-RISCO-RUG.md) |
| T20 | A resposta de um operador da cadeia é evidência. Só dois diferentes, de acordo, provam um colapso, e só a prova entra em memória, classe ou rótulo (29/12/2026) | Um nó errado marcaria um criador para sempre | [CONTRACTS](CONTRACTS.md) |
| T21 | Um fato leva a hora em que ficou conhecido, e não a da ocorrência nem a da pergunta (29/12/2026) | Senão o aprendizado usaria o futuro | [CONTRACTS](CONTRACTS.md) |
| T22 | O canal tem dois formatos, e o antigo nunca é apagado (29/12/2026, proposta desta rodada) | Quem ficou meses sem atualizar ainda recebe a versão de transição | [REVISAO-INFRAESTRUTURA](../../REVISAO-INFRAESTRUTURA.md) |
| T23 | O programa só troca o atualizador com confirmação do usuário, sobre um arquivo conhecido por hash, com conferência antes e cópia do anterior (29/12/2026, proposta) | Ele abre o programa: um defeito ali impede tudo | [REVISAO-INFRAESTRUTURA](../../REVISAO-INFRAESTRUTURA.md) |
| T24 | A proteção financeira não tem opção: sem prova de que a carteira está completa, ela não compra, e as saídas seguem (30/12/2026, pedido do Kauan, P1.1) | Comprar sobre um saldo errado estraga a amostra, e segurar uma saída aumenta a perda | [REVISAO-P11-INTEGRIDADE](../../REVISAO-P11-INTEGRIDADE.md) |
| T25 | Correção que muda o que o motor vê, ou quando age, nasce desligada, abre coorte própria e grava cada diferença (30/12/2026, pedido do Kauan, P1.1) | Sem isso, o efeito se mistura com o mercado | [CONTRACTS-P11](CONTRACTS-P11.md) |
| T26 | Uma janela de avaliação é registrada antes, tem fim fixo e não pode ser encerrada, estendida ou apagada. Repetir exige prova mais forte (31/12/2026, proposta, P1.1) | Parar no melhor dia aprovaria 13,4% de estratégias sem vantagem, e não 2,7% | [REVISAO-P11-PRONTIDAO](../../REVISAO-P11-PRONTIDAO.md) |
| T27 | A identidade da interface é a ZIKAO, com a logo Vigília 06 nos arquivos originais. Onde o protótipo e o código divergem no comportamento, o código manda: o F12 não pede confirmação (31/12/2026, pedido do Kauan, em revisão) | Trocar a aparência não pode mudar o que um comando faz | [REVISAO-ZIKAO](../../REVISAO-ZIKAO.md) |
| T28 | A BNB fica no motor V7.4, e Solana e Ethereum têm um ciclo novo, com carteira, coorte, custos e arquivos por rede (31/12/2026, P2, na build 530) | Operar as três sem mudar as decisões e a amostra da BNB | [CONTRACTS-P2](CONTRACTS-P2.md) |
| T29 | O que consulta a rede nasce desligado, e "Ligar as três redes" liga tudo de uma vez, inclusive o preço depois da venda (31/12/2026, P2, na build 530) | Atualizar o programa não pode começar consultas sozinho | [REVISAO-RODADA-P2](../../REVISAO-RODADA-P2.md) |
| P2.1 | Em revisão em 02/01/2027. O filtro visual escolhe a rede ou o consolidado. O Auto Paper de cada rede preserva a preferência geral de preços após a venda. | Nenhuma mudança de filtro reconfigura a operação. Cada livro atual entra uma vez no patrimônio simulado. | [Revisão P2.1](../../REVISAO-P21.md) |
| T30 | Uma carteira com outro capital é outra carteira, com outra pasta. A anterior guarda o livro, só vende e não entra no saldo da nova (01/01/2027, P2) | Um aporte nunca pode parecer lucro | Teste `p2 ciclo carteira anterior` |
| T31 | Os limites de liquidez e de volume da Ethereum são cinco vezes os da BNB, como a entrada. Nenhum limite das redes novas é mais frouxo que o da BNB (01/01/2027, P2) | US$ 25 em um pool de US$ 3 mil teria cinco vezes o impacto | [STRATEGIES](STRATEGIES.md#limites-por-rede), teste `p2 contrato limites` |
| T32 | Sem nenhum nó da rede respondendo por um minuto, ela para de comprar. As posições seguem com o preço de mercado (01/01/2027, P2) | O que libera uma compra é lido na cadeia | Teste `p2 ciclo nos degradados` |
| T33 | O controle de US$ 5 e o estudo de tamanhos só ouvem a avaliação do ciclo. Não consultam a rede e não mudam a entrada (01/01/2027, P2) | Um estudo não pode gastar a cota das saídas | [Hipóteses](../../REVISAO-P2-HIPOTESES.md) |
| T34 | Uma pergunta passa por desenvolvimento e por validação posterior antes de virar hipótese, com 45 contratos e 5 dias. Só o teste com contratos novos prova (01/01/2027, P2.1) | Escolher e conferir no mesmo período acha vantagem onde não há | [Hipóteses](../../REVISAO-P2-HIPOTESES.md) |
| T35 | Pool vazio lido na cadeia é comprovado. Visto só por cotações, é suspeita. Nenhum dos dois prova intenção. Nenhum modelo é treinado com menos de 100 contratos independentes e 14 dias (01/01/2027, P2) | | [Análise](../../REVISAO-P2-ANALISE.md) |
| T36 | A auditoria S2 recusa também lista, espera ou limite que o dono controla, honeypot do mesmo criador e mudança para pior depois da primeira leitura. Indicadores de bundle, sniper, insider e criador só são registrados (01/01/2027, P2) | Um indicador sem precisão medida não pode decidir. As amostras da S1 e da S2 não se misturam | [Segurança](../../REVISAO-P2-SEGURANCA.md) |
| T37 | O cartão de PnL mostra o registro. Outra moeda é só apresentação, com uma cotação verificável do momento da operação. Sem ela, fica em US$. Sem capital comprovado não há percentual (02/01/2027, pedido do Kauan, na build 530) | Uma conversão inventada mudaria o que o registro prova | [REVISAO-530-CARTAO](../../REVISAO-530-CARTAO.md) |
| T38 | O modelo ZIKAO do cartão é o padrão de quem começa. Quem já tem um estilo só muda quando pede, e pode voltar (02/01/2027, pedido do Kauan, na build 530) | Atualizar não pode apagar uma escolha | Teste `530 cartao estilo antigo` |
| T16 | Etapas futuras não têm número de build | Os números 520 a 525 foram usados por outros conteúdos, e o roadmap ficava errado a cada publicação | [ROADMAP](../../ROADMAP.md#numeração) |

## Prazos da validação de 72 horas

Interrompem a contagem: scanner sem resposta útil por mais de 300 s, posição sem avaliação válida ou monitor parado por mais de 60 s, programa sem registro por mais de 90 s, ou registro perdido e serviço desligado, na hora. Liquidez suspeita não conta como avaliação. Compra ou venda não é exigida.
