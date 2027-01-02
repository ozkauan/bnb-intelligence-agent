# Histórico de defeitos

Atualizado em 02/01/2027. Resume causa e correção. A prova completa está no relatório de cada build.

## Conhecidos e ainda abertos

- **P2.1 em revisão, 02/01/2027.** A seleção de redes substituía o Pulse e as preferências por grades, o cabeçalho permanecia na BNB e o cartão somava livros anteriores. Correções e limites no [relatório](../../REVISAO-P21.md).

| Defeito ou limite | Onde afeta | Situação |
|---|---|---|
| Venda atrasada em queda rápida: mediana simulada de cerca de 26 s na 524 e 20 s com a regra da 521. A causa principal é a cópia guardada pelo DEX Screener. A espera por ordem incerta soma cerca de 6 s | 521 e 524. A espera é só da 524 | Sem correção no motor. Alternativa medida no PR 24 |
| Cotação de queda pode ficar incerta sem prazo, enquanto o endereço em uso repetir a cópia antiga | 524 e 525 | **Confirmado** no PR 24 (`0479300`), por 60, 120 e 300 s em teste. Causa: cada repetição da cópia conta como confirmação. Nunca visto custando uma saída, em amostra pequena. Sem correção no motor. Teste `saidas: divergencia persistente` |
| A página de pools novos só é baixada a cada 180 a 240 s, com ciclo de 30 s. É por ela que 99% dos pools são descobertos | Desde a 510 | **Confirmado** na P1. Causa: resposta da memória (120 s) reinicia a espera de 90 s. Teste `p1 descoberta renovacao do scanner atual`. **Corrigido atrás da opção `scanner_corrigido`**, desligada de fábrica (P1.1). Ligar abre outra coorte. [Relatório](../../REVISAO-P11-SCANNER.md) |
| Um pedido do scanner sem resposta apaga do radar até 30 tokens e a auditoria deles. Quando uma das duas páginas da GeckoTerminal falha, o que ela tinha trazido antes é jogado fora | Motor, até a 527 | **Confirmado** na P1.1 (`p1.1 scanner janela` e `falhas`). Corrigido atrás da mesma opção `scanner_corrigido` |
| A fila experimental de pools novos alongava a espera depois de uma recusa, prendia o token por 48 horas, seguia só o primeiro pool e perdia o que chegava com o estudo cheio | Só o estudo da P1, desligado | **Confirmado** com os vetores do laboratório 44 do Duet. Corrigido na P1.1 (`p1.1 scanner vetores do Duet`). O scanner corrigido repetia três dos erros, também resolvidos (`vetores no corrigido`) |
| O custo simulado é o mesmo em qualquer pool, cobra o impacto nos dois lados e não vê outra carteira no mesmo pool | Todas | Medido na P1 e na P1.1, sem mudança no motor: pesado demais em US$ 5 na BNB Chain e leve demais quando três carteiras entram juntas com cerca de US$ 100 ou mais num pool de US$ 50 mil. A fórmula confere com a referência; o que difere são gas e taxa configurados. Ver [REVISAO-P11-CUSTOS](../../REVISAO-P11-CUSTOS.md#o-motor) |
| Um HTTP 429 recebido pelo scanner cala também o monitor de saídas, pelo prazo do `Retry-After` | Motor, até a 527 | **Confirmado** no código (`p1 cotacoes pausa compartilhada`). Nenhum 429 do DEX Screener em 26 h de uso real. **Corrigido atrás da opção `filas_saida`**, desligada de fábrica (P1.1, [saídas](../../REVISAO-P11-SAIDAS.md)). Ligar abre outra coorte |
| Relógio do computador atrasado adia as saídas até a hora antiga: a cotação nova não substitui a guardada, e a pausa por 429 se prolonga | Motor, até a 528, com ou sem `filas_saida` | Medido na [revisão do PR 47](../../REVISAO-RODADA-P11.md#o-que-fica-aberto): 10 min atrás, 485 s para vender, contra 5 s. 60 s atrás, 55 s. Raro. **Corrigido atrás da opção `relogio_protegido`** (P2), desligada: a venda sai na primeira passagem, e a volta do relógio é sempre registrada. Teste `p2 saidas bnb relogio`. Ligar abre outra coorte |
| Um candle com casas decimais erradas entra em suporte, resistência e estrutura | Motor, até a 527 | **Confirmado** com dado simulado. `CandleAudit` só anota |
| O motor pede até 6 consultas por minuto à GeckoTerminal, e a fonte documenta cerca de 5 | Motor, até a 527 | **Sem sinal de dano** com o limitador atual: uma recusa em cerca de 1.630 pedidos da 521. 78 das 79 recusas citadas na P1 vieram de uma build antiga, sem limitador (P1.1). O limite continua em 6 |
| A observação da Solana (P1) compara o preço com os saldos sem a reserva virtual do PumpSwap, e aponta diferença onde não há | Só o estudo `rede_solana`, desligado | **Confirmado** em pools reais em 31/12/2026: 0,79 a 0,94. O scanner da P2 já soma a reserva. O estudo antigo não foi corrigido |
| A aba Estratégias trata amostra incompleta como completa | 524 | Só o laboratório. Corrigido no PR 16 |
| Atraso de cerca de 2 s na abertura do programa | 521 e 524 | Causa não investigada a fundo |
| O grupo de teste `impostos` falhou uma vez e não repetiu | Testes | Causa não provada. O teste passou a mostrar o estado da fonte |
| `p1.1 scanner mesmas regras` falha com a máquina carregada ou a página lenta | Testes, e a coluna de motivo de `motor_experimental.csv` com `scanner_corrigido` ligado | **Causa provada** em 31/12/2026: o modelo do scanner atual não conta a demora da página, e três ciclos caem em cima do limite de 90 s. Nenhum julgamento muda. Corrigir o modelo antes de ligar a opção. [Medidas](../../REVISAO-529.md#4-o-teste-instável-p11-scanner-mesmas-regras) |
| O grupo de teste `526 marcadores e operacoes` falhava às vezes com a máquina ocupada | Testes | **Corrigido** na rodada P1. O teste lia as marcas antes de gravados os eventos que a leitura das sessões antigas põe na fila. Provado com um atraso forçado |

Já corrigidos e publicados: cotação repetida em compra e venda e relógio errado (524), relatórios posteriores ao corte no ZIP, medianas do Shadow sem as perdas quase totais e contrato comprado contado como rejeição (526).

## Corrigidos na P2, ainda não publicada

Seis defeitos achados na integração, nove na revisão independente e um na suíte do Windows, todos em código novo. Os da segunda etapa, de 01/01/2027, estão na tabela abaixo. A lista, com causa e teste, está na [seção 20 do relatório](../../REVISAO-RODADA-P2.md#20-defeitos-da-primeira-etapa-até-9a8ad76). Os dois que mais importam: a venda usava liquidez que já tinha saído (`p2 revisao drenado`), e uma compra em espera parava o scanner (`p2 ciclo confirmacao`).

| Defeito (01/01/2027) | Causa raiz |
|---|---|
| A Solana recusava com HTTP 429 todas as leituras de dono, e a pausa calava o nó inteiro | Não era excesso de consultas. Um lote levava duas buscas `getTokenAccountsByOwner`, que o nó público recusa em qualquer ritmo. Agora a pausa é por método. Testes `p2 scanner nos` |
| O aviso de casas decimais trocadas era falso na PumpSwap e podia esconder o preço de uma posição | A comparação não somava a reserva virtual. Teste `p2 scanner unidades` |
| O relatório chamava de "sem resposta" o que ainda ia ser respondido | Dois estados no mesmo nome. Teste `p2 analise estados` |
| O limite de 5 GB só cobria os registros detalhados | Teste `p2 analise espaco` |
| Recusas sem preço ou sem vaga ficavam fora da contagem por motivo | A contagem vinha depois da vaga. Teste `p2 analise funil` |
| Uma pergunta de hipótese era escolhida e conferida no mesmo período | Não havia validação posterior. Teste `p2 hipoteses prova` |
| A auditoria da Ethereum não lia lista, espera nem limite por operação que o dono controla | Os campos da fonte não eram consultados. Corrigido nas regras S2. Teste `p2 seguranca limites e historico` |
| O segundo nó da Solana era dado como caído quando só recusava uma pergunta grande | Ele aceita 10 contas por pergunta, e iam até 91. A leitura se divide, e falta de uma parte é falha inteira. Teste `p2 scanner nos` |
| Carteira que não pôde ser lida mostrava o saldo de fábrica e custos zero | O desconhecido virava número. Teste `p2 revisao carteira nao lida` |
| Limite por operação do contrato comparado depois do imposto | O contrato limita o que sai do pool. Teste `p2 revisao limite com imposto` |
| Ordens que falham na Ethereum custavam zero | A tabela não tinha a medida, e o desconhecido virou zero. Teste `p2 contrato falhas` |
| O preço depois da venda quase nunca chegava com o scanner cheio | O vendido pedia por último, e a cota da rede já tinha acabado. Agora pede antes do scanner. Só a análise usa esse preço. Achado no teste longo com dados reais. Teste `p2 revisao vendido com fila` |
| O nó principal da Solana ficava até uma hora de fora | A espera dobrava a cada recusa, mesmo quando o nó pedia 10 s. Só ele lista os donos, e as auditorias paravam. Achado no teste longo com dados reais. Teste `p2 scanner nos metodo` |
| `p2 seguranca natureza e filtros` falhava entre 22h e 24h UTC | Só do teste: o dia virava no meio dele |
| `p1.1 saidas evidencias` falhava às vezes em computador lento | Só do teste, desde a 529: ele exigia que a queda fosse o último fato, e um relógio de um segundo publicava o custo em seguida |

## Corrigidos e publicados na 528

| Defeito | Causa raiz |
|---|---|
| Estudo congelado com os dois cortes na mesma hora, e recusado na exportação seguinte (D1) | A hora das amostras em 60% e 80% podia ser a mesma, e o congelamento não conferia |
| Com `cortes.json` perdido, a base podia ser dividida de novo sem aviso (D2) | O manifesto era procurado por um trecho exato, e a pasta sem ele parecia nova |
| O atualizador antigo perde a versão anterior guardada se o computador cair no meio da troca | Grava o código novo antes do número da versão, sem registro da troca. Corrigido só no atualizador 2. Teste `defeito conhecido do antigo` |
| Tamanho menor no manifesto cortava a tabela, e a exportação dizia que deu certo | O tamanho não era conferido com o conteúdo nem com a sequência |
| Refazer uma tabela com registros incompletos apagava linhas que só a pasta tinha | Refazer não conferia se faltavam registros |
| Dois ativos da Solana podiam virar uma só chave (P1). Sem dado afetado | `AssetKey` passava todo endereço para minúsculas. Teste `p1 redes identidade` |
| O simulador de execução (P1, nunca publicado) ignorava a taxa mínima da curva da Four.meme e errava em mais onze pontos. O limite "o impacto fica no pool" chegava a mostrar lucro numa retirada de liquidez | Conta sem referência independente. [Lista](../../REVISAO-P11-CUSTOS.md#defeitos-e-lacunas-do-simulador). Teste `p1.1 custos referencia` |
| Depois da perda de todos os registros, exportar para a pasta antiga apagava a última cópia das tabelas. Já existia na 527 | A base nova recomeça do número 1 e não tem salto. Teste `aprendizado ultima copia` |
| Manifesto antigo ou trocado tornava provisório um estudo que perdeu `cortes.json` | O relatório de prontidão só era lido sem o manifesto |

## Corrigidos na 529

Integridade financeira, rodada P1.1 (`src/240`, `src/241`), grupos `p1.1 integridade`. Relatório: [REVISAO-P11-INTEGRIDADE](../../REVISAO-P11-INTEGRIDADE.md).

| Defeito | Causa raiz |
|---|---|
| Venda feita com o disco recusando sumia ao fechar, e a posição voltava aberta | O fechamento não gravava durante a espera de 20 s, mesmo com o disco já de volta |
| Cópia antiga aceita como atual: a mesma posição podia ser vendida outra vez, e o token, comprado de novo | Nada fora do arquivo dizia qual era a última operação |
| Quantidade ou custo alterado no arquivo passava sem aviso | A conferência via caixa e resultado, e não a quantidade |
| Pico da venda parcial perdido em uma queda | Duas gravações para um só passo |
| Falha no registro de custos deixava caixa creditado sem a venda no histórico | O caixa mudava antes de um passo que podia falhar |
| Dois danos no mesmo segundo paravam a simulação | Nome repetido para o arquivo danificado |
| Os estudos ouviam uma compra ou venda antes de ela entrar na carteira (A1 do laboratório 46) | O aviso saía no começo da operação. Agora sai depois da gravação |
| Operação que só existia na memória ia para o histórico permanente, e a sessão era marcada como bem encerrada (A4) | O histórico não olhava se a carteira tinha gravado |
| Troca de arquivo interrompida com o `.tmp` completo, e queda na primeira compra de uma carteira (A5) | A abertura não lia o `.tmp`, e parava quando só havia o diário |

Revisão do PR 47 pelo Claude, 31/12/2026, grupos `p1.1 revisao`. Detalhe: [seção 14](../../REVISAO-RODADA-P11.md#14-revisão-do-claude).

| Defeito | Causa raiz |
|---|---|
| Bloqueio de integridade sumia ao reabrir quando o disco recusava a linha dele | A linha recusada não era tentada de novo. Agora também espera na pasta de emergência |
| Diário ocupado por outro programa na abertura parava a simulação | Leitura sem nova tentativa |
| Duas posições iguais sem identidade paravam todas as gravações | Chave repetida em um dicionário |
| Cópia de emergência: bloqueava de novo depois de liberada, podia ser sobrescrita pela linha do bloqueio, e a venda guardada nela se perdia se o arquivo estivesse ocupado | A cópia julgada ficava no lugar, era lida sem nova tentativa e só o número de operações era comparado |
| Relógio atrasado calava as consultas das saídas, só com `filas_saida`. A venda ainda espera, ver os abertos | A cota e as pausas usavam a hora do computador sem notar a volta |
| A execução simulada (P1) nunca usava o preço das cotações | O estudo ouvia a cotação antes de ela ser classificada, e o teste a entregava já classificada |

Relatórios: [REVISAO-APRENDIZADO](../../REVISAO-APRENDIZADO.md#integridade-da-exportação-depois-da-527) e [REVISAO-INFRAESTRUTURA](../../REVISAO-INFRAESTRUTURA.md).

Rodada P1, no acesso web dos estudos (`src/201`): a soma das redes passava da cota da fonte, `Retry-After` em data era ignorado e a cota da GeckoTerminal estava acima da documentada. Teste `p1 cotacoes acesso web`. Relatório: [REVISAO-P1-COTACOES-SAIDAS](../../REVISAO-P1-COTACOES-SAIDAS.md).

## Corrigidos na rodada P0, publicados na 527

| Defeito | Causa raiz | Teste |
|---|---|---|
| `pool_reserve.csv` com a hora do bloco três horas adiantada | Hora sem fuso tratada como local. Só o registro errava: o motor comparava o instante certo | `horarios fusos`, `horarios quarentena` |
| O agente repetia consultas que voltariam recusadas | −32602 tem quatro causas diferentes, e todas eram repetidas | `rpc causas`, `rpc agente` |
| Rejeitados sem vaga ou interrompidos sumiam das contas | Não entravam em nenhum denominador | `rpc rejeitados casos` |
| Shadow seguia com lotes de 30 depois de um limite da fonte | Sem pausa nem retomada gradual | `rpc rejeitados no programa` |

A revisão independente de `0fcc758` achou defeitos nos próprios estudos novos, corrigidos em duas rodadas: [seção 13](../../REVISAO-RODADA-P0.md#13-rodada-corretiva-de-29122026) e [seção 14](../../REVISAO-RODADA-P0.md#14-segunda-revisão-independente-de-29122026) do relatório.

**Aberto, espera autorização:** bloco ausente dentro de um lote é aceito como leitura parcial. A correção (`StrictBlocks`) existe, está desligada e exige coorte nova.

Defeitos que só existiram durante a rodada estão nos relatórios de cada frente.

## Corrigidos na 524

| Defeito | Causa raiz | Teste |
|---|---|---|
| Cotação antiga substituía a mais nova | Hora de recebimento usada como hora do preço, e a fonte repete a mesma resposta por até 30 s | `522 cotacoes` |
| Compra com a mesma cotação que criou a ordem | A confirmação não exigia preço novo | `522 confirmacao da compra` |
| Liquidez suspeita travava a carteira sem prazo | Não havia estado intermediário entre suspeita e perda | `522 quarentena` |
| Quarentena liberada com conteúdo congelado ou copiado | Ordem das verificações e repetição contada como observação | `524 revisao quarentena` |
| Criador com percentual inválido passava | Sem validação de faixa | `522` |
| Estudos usavam cotação recusada pelo motor | O retorno da conferência era ignorado | `522 revisao acompanhamento` |
| Laboratório comprava o que o motor recusaria | Aceitava foto repetida e leitura velha | `524 lab revisao GMC` |
| Imposto desconhecido contava como zero no laboratório e no replay | Ausência convertida em valor | `524 lab`, `522` |
| Relógio do computador errado em mais de 60 s impedia confirmar perda total e sair da quarentena | Hora da rede comparada com a hora local. Agora vem do cabeçalho `Date`, com dois servidores de acordo | `524 relogio do computador` |
| ZIP misturava dois instantes: carteiras do início e operações do fim | Cópias em momentos diferentes da exportação em segundo plano. Só existia na 524 | `524 exportacao durante operacoes` |
| Consulta lenta dos estudos segurava a cotação de uma posição | O .NET abre só duas conexões por servidor. Agora são oito | `524 consultas simultaneas` |
| Relatório automático anterior era apagado | Controle atrasado reutilizava o número | `524 diagnostico numeracao` |
| Narrativa "orgânica" com a fonte desligada | Não havia registro de cobertura | `523 cobertura` |
| Estudos sociais recebiam tentativa que não houve | Todos os pendentes eram atualizados | `524 revisao estudos sociais` |
| Exportação travava a tela por 5 s | Escrita na thread da tela | `524` |
| Resumo dizia "0 falhas" de RPC | Erro do nó classificado como resposta vazia | `524` |

Relatórios: [REVISAO-INTEGRACAO](../../REVISAO-INTEGRACAO.md), [522](../../REVISAO-522.md) e [523](../../REVISAO-523.md).

## Corrigidos na 526, na rodada corretiva

Apontados pelo ChatGPT nas auditorias de 27 e 28/12/2026. O último sobre a coorte foi achado pelo Claude ao trocar o número da build.

| Defeito | Causa raiz | Teste |
|---|---|---|
| Trecho em pausa voltava depois de queda ou com outros parâmetros | O estado salvo não era conferido na abertura seguinte | `526 retomada reaberta` |
| Exportação seguinte podia pular acontecimentos | O marcador avançava sem a tabela entregue, e tamanho igual valia como conteúdo igual | `526 entrega das exportacoes` |
| Um 429 do Shadow deixava as posições sem preço | Pausa e cota comuns | `rejeicoes isolamento` |
| Estudo das saídas usava o nó principal do agente | Mesma ordem de nós | `saidas: reserva do agente` |
| Tamanho da entrada avaliado com outra coorte | Escolhia a última com posições encerradas | `evolucao na janela` |
| Três dias de calendário valiam como três dias observados | Não usava o tempo válido | `evolucao leituras` |
| Exportação refeita dada como conferida com lacunas diferentes, e LEIA-ME em desacordo com a tela | Comparava só a quantidade, antes da conferência | `526 refazer com identidade` |
| Rejeições de uma coorte ou estratégia contadas em outra | Atribuição só pelo horário | `evolucao atribuicao` |
| Coorte nova quando o arquivo de controle se perde na versão em uso | A tabela de versões não conhecia a própria build. Escondido pelo número 525 | `526 controle perdido` |
| Hora com duas configurações ia inteira para a última | Um só resumo por hora | `526 horas divididas` |

Relatório: [REVISAO-RODADA-ESTRUTURAL](../../REVISAO-RODADA-ESTRUTURAL.md).

## Corrigidos no PR 18, regras R2

Achados pela revisão do ChatGPT no laboratório de rejeições. Nenhuma compra ou venda dependia deles.

| Defeito | Causa raiz | Teste |
|---|---|---|
| Alvo confirmado depois de uma lacuna | A sequência só recomeçava se o preço caísse abaixo do alvo | `rejeicoes auditoria do PR 18` |
| Queda extrema contada como alta anterior ao esvaziamento | Alta e queda usavam o mesmo horário | `rejeicoes auditoria do PR 18` |
| A leitura de registros antigos podia usar decisão posterior ao estudo. Sem ocorrência nos dados vistos | A busca aceitava 5 s depois do início ou a primeira decisão | `rejeicoes sem informacao futura` |
| Cobertura parcial aparecia como rejeição correta | Não havia categoria própria | `rejeicoes auditoria do PR 18` |

## Corrigidos na 521

| Defeito | Causa raiz |
|---|---|
| Configuração cortada em 1.500 caracteres no diagnóstico | Limite por célula |
| Validação de 72 h aceitava resposta vazia como monitor em dia | Contava ausência de falha, não avaliação por posição |
| Silêncio do scanner escondido ou inventado | A hora gravada era a do fim do ciclo, não a da coleta |
| Conteúdo sensível podia sair no ZIP | A conferência avisava, mas não retirava |
| Registros não voltavam depois de faltar espaço | Falta de espaço e erro de disco eram o mesmo estado |

Relatório: [REVISAO-521](../../REVISAO-521.md).

## Corrigidos na 515 a 518

| Defeito | Causa raiz |
|---|---|
| Limite diário errado depois das 21h no Brasil | Datas voltavam em UTC após reiniciar |
| Stop não disparava sem GoPlus | A saída exigia auditoria recente |
| Compra manual com poder crítico do dono ativo | Não passava pelos mesmos bloqueios |
| Venda com imposto desconhecido tratado como zero | Ausência convertida em valor |
| Um arquivo danificado travava tudo | Sem recuperação por cópia |
| Falha no replay bloqueava posições | Estados misturados |
| Pool zerado deixava a posição aberta sem mostrar a perda | A resposta sem liquidez era descartada |
| Contrato aprovado sem conferência no RPC | Só os reprovados eram consultados |

Relatórios: [515](../../REVISAO-515.md), [516](../../REVISAO-516.md) e [518](../../REVISAO-518.md).

## Padrões que se repetem

Verifique estes quatro primeiro ao revisar código novo:

1. **Ausência virando valor:** imposto, liquidez ou resposta vazia tratados como zero ou como sucesso.
2. **Hora errada:** recebimento, processamento e fim do ciclo usados como hora do dado.
3. **Cópia contada como evidência nova:** a mesma resposta recebida outra vez.
4. **Caso sem dados fora do denominador:** a amostra parece melhor do que é.
