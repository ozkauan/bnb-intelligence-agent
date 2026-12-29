# Rodada P0: segurança on-chain, prevenção de rug pulls e base para aprendizado

28/12/2026, sobre a build 526, com a [rodada corretiva](#13-rodada-corretiva-de-29122026) e a [segunda revisão](#14-segunda-revisão-independente-de-29122026) de 29/12/2026 já aplicadas. Relatório para a revisão independente, aprovado em 29/12/2026 e **publicado na [build 527](REVISAO-527.md)**. As seções abaixo descrevem a situação na data de cada uma. Segue só paper trading, com entrada de US$ 5, os mesmos stops, alvos, limites e parâmetros, e o J7 desconectado.

**Em uma frase:** o programa ganhou os instrumentos para medir rug pulls, carteiras ligadas e resultados futuros, tudo sem influenciar compras ou vendas. Nenhum deles rodou ainda com a rede real, então nada está provado sobre evitar perdas.

## 1. PRs e commits

| PR | Conteúdo | Commit |
|---|---|---|
| [34](https://github.com/ozkauan/bnb-intelligence-agent/pull/34) | **Integração final.** É o que deve ser revisado | O último do PR |
| [29](https://github.com/ozkauan/bnb-intelligence-agent/pull/29) | Contratos comuns, plano da nuvem e memória | `5143932` |
| [31](https://github.com/ozkauan/bnb-intelligence-agent/pull/31) | Frente A, rug pull | `c3bbc9f` |
| [33](https://github.com/ozkauan/bnb-intelligence-agent/pull/33) | Frente B, carteiras | `f89eb2c` |
| [32](https://github.com/ozkauan/bnb-intelligence-agent/pull/32) | Frente C, RPC, horários e Shadow | `9259cf4` |
| [30](https://github.com/ozkauan/bnb-intelligence-agent/pull/30) | Frente D, dados para aprendizado | `8ea3fe7` |

Se for aprovada, entra por **um** merge do 34, depois de receber o número da build. Os outros são encerrados sem merge. A última revisão independente foi feita sobre `0f8dce9`. A diferença está em [`0f8dce9...`](https://github.com/ozkauan/bnb-intelligence-agent/compare/0f8dce9...claude/integracao-p0).

## 2. O que foi implementado

| Frente | Funciona hoje, no código e nos testes | Detalhe |
|---|---|---|
| A | Trocas lidas do evento do pool; quem controla a LP em V2 e V3; vendas de fato realizadas; vigia de colapso, confirmado só quando dois operadores concordam; classe de risco com evidências, suspeitas e ausências separadas | [REVISAO-RISCO-RUG](REVISAO-RISCO-RUG.md) |
| B | Primeiros compradores, grupos por ligação demonstrada, insiders, snipers, memória de criadores entre sessões e concentração sem pool, queima e corretoras | [REVISAO-CARTEIRAS](REVISAO-CARTEIRAS.md) |
| C | Causa de cada recusa de RPC, horários em UTC, acesso próprio à cadeia com cota e pausas, qualidade das cotações e um desfecho para cada rejeitado | [REVISAO-ACESSO-CADEIA](REVISAO-ACESSO-CADEIA.md) |
| D | Amostras imutáveis do que se sabia em cada momento, resultados em 5, 15, 30, 60 e 120 minutos, divisão por data, exportação e relatório de prontidão. Nenhum modelo treinado | [REVISAO-APRENDIZADO](REVISAO-APRENDIZADO.md) |
| E | **Só plano:** motor separado da tela, servidor 24 horas, Linux, banco, trava contra dois motores, aprendizado offline e outras redes | [CLOUD](docs/memoria/CLOUD.md) |
| Integração | Formatos comuns, telas, testes conjuntos e conferência automática de decisões, consumo e tamanho no Windows | [CONTRACTS](docs/memoria/CONTRACTS.md) |

### Hipóteses

| Hipótese | Resultado |
|---|---|
| O colapso é retirada de LP, e não venda grande | **Inconclusiva**. Em 1.819 de 2.012 quedas gravadas (90%), a conta sobre preço e liquidez informados pela fonte é compatível com retirada. É inferência: nenhum caso foi conferido em evento on-chain |
| O preço pode ficar parado enquanto a liquidez some | **Confirmada** no que a fonte informa: 151 de 2.012 quedas (7,5%). Pode ser só atraso da fonte |
| Uma cotação recusada pelo motor pode trazer o primeiro sinal | **Confirmada em só 8 casos** |
| `pool_reserve.csv` sai três horas adiantado | **Confirmada** e corrigida. Só o registro errava |
| O agente repetia consultas que voltariam recusadas | **Confirmada** e corrigida |
| Rejeitados sem acompanhamento sumiam das contas | **Confirmada** e corrigida. O tamanho do efeito é inconclusivo |
| Dá para coletar dados de aprendizado sem consulta nova | **Confirmada** |
| Os estudos ligados não mudam decisões | **Confirmada** nos testes, com cadeia simulada |
| Uma retirada parcial avisa antes do colapso | **Refutada** nas cotações, com leituras a cada 31 s na mediana: 6 de 2.012. Eventos on-chain não foram lidos |
| Dado ausente da GoPlus é sinal de segurança | **Refutada** |
| O deslocamento de três horas afetava o motor | **Refutada** |
| −32602 é sempre temporário | **Refutada** |
| Mesmo bloco ou mesma corretora bastam para ligar carteiras | **Refutada como regra** |
| Só escutar basta para todos os horizontes de resultado | **Refutada**: há preço em 27% dos casos aos 15 minutos e 26% aos 60 |
| Zero vendas indica rug pull | **Inconclusiva**. Agora só conta quando o período todo foi lido |
| LP bloqueada ou queimada reduz o colapso | **Inconclusiva**: 6 casos |
| Avisar antes permitiria vender | **Inconclusiva**. No caso de referência já não havia liquidez no primeiro aviso |
| Bundles, insiders e snipers preveem prejuízo | **Inconclusiva**: não há dado real |
| Já há dados para treinar | **Inconclusiva**: a base começa vazia |

## 3. O que ficou incompleto

| Item | Motivo |
|---|---|
| Qualquer estudo com a rede real | O ambiente de desenvolvimento não alcança os nós da BNB Chain |
| Origem do BNB das carteiras, e por isso o financiador | Envio de BNB não gera evento. Exige índice com chave |
| Eventos de mais de cerca de 70 minutos | Limite dos nós sem chave |
| LP em V4, Infinity e curva de lançamento | Sem leitura. Aparece como desconhecida, com o motivo |
| Bloco ausente dentro de um lote do motor | A correção muda a rapidez com que um pool vazio é provado. Está desligada e espera autorização e coorte nova |
| Preço aos 15 e 60 minutos em cerca de três de cada quatro amostras | Só escutar não basta. Completar exige consultas |
| Bloqueadores e corretoras fora da lista | Ficam como não identificados, nunca como seguros |
| Efeito de qualquer sinal sobre o resultado | Precisa de semanas de coleta |

## 4. Fontes e APIs

- **Do motor, iguais às da 526:** DEX Screener, GeckoTerminal, GoPlus, Honeypot.is, PublicNode, nó oficial da BNB Chain e NodeReal sem chave.
- **Novas, só para os estudos e desligadas:** `rpc-bsc.48.club`, `rpc-bsc.blockmachine.io` e `bsc.api.pocket.network`, públicas e sem chave.
- Nenhum serviço pago, conta ou chave foi criado.

## 5. O que depende de chave ou autorização

| Item | O que falta |
|---|---|
| Origem do BNB e histórico longo | Conta gratuita na NodeReal, criada pelo Kauan, e um campo que guarde a chave cifrada |
| `StrictBlocks` | Autorização e coorte nova |
| Usar qualquer sinal como filtro ou saída | Amostra, validação separada, autorização e coorte nova |
| Etapas da nuvem | Autorização por etapa. A recomendação é começar pela separação do motor, sem custo |

## 6. Testes

| Verificação | Resultado |
|---|---|
| Suíte completa no Windows, neste PR | No commit final. O número está na [descrição do PR 34](https://github.com/ozkauan/bnb-intelligence-agent/pull/34), porque só existe depois do último commit |
| Suíte no Linux, com as quatro correções juntas | 235 grupos, cerca de 337 mil verificações, 0 falhas. Ficou fora só `524 video com som`, que leva 7 minutos e roda no Windows. Os 73 grupos desta rodada rodaram de novo com um relógio em passos de 15,6 ms, sem falha |
| Windows em cada PR | O resultado do commit final de cada um está na descrição do PR 34 |
| O que o Windows apontou antes da primeira revisão | `horarios quarentena`, na frente C: a troca de fuso simulada pelo teste não alcançava `DateTime.Now` no .NET Framework. O teste foi corrigido, e o programa não tinha defeito. `aprendizado janela`, na integração em `4178fb2` (335.523 verificações, 1 grupo com falha): defeito real, descrito abaixo. `saidas: reserva do agente`, em `79ea381` (335.431 verificações, 7 grupos com falha): corrida de um teste que já vinha da 526. O relógio de 500 ms da janela às vezes iniciava o estudo das saídas antes do teste, e os outros seis grupos falharam por herdar a recusa simulada. Com esse relógio a 5 ms, o teste antigo falha em 5 de 12 vezes e o corrigido em nenhuma de 12. As verificações dele não mudaram, e o programa também não |
| Testes existentes | Nenhum enfraquecido, pulado ou apagado |

### O que o pedido exigia

| Cenário | Grupo de teste |
|---|---|
| Liquidez some com preço parado | `p0 rug vigia`, `p0 conjunto rug pelo acesso`, `aprendizado resultado` |
| Token legítimo sem vendas no início | `p0 rug vendas`, `p0 rug classes` |
| LP parcialmente bloqueada, vencida ou sem informação | `p0 rug lp bloqueio`, `p0 rug lp falhas` |
| Liquidez concentrada | `p0 rug lp v3` |
| Retirada parcial e total | `p0 rug lp v2`, `p0 rug confirmacao` |
| Bundle falso positivo e mesma corretora | `p0 carteiras grupos`, `p0 carteiras origem do BNB` |
| RPC falha ou atrasa | `rpc falhas`, `rpc causas`, `p0 carteiras falhas`, `p0 rug trocas falhas` |
| API fora do ar | `rpc isolamento`, `fontes fora do ar` |
| Relógio incorreto | `horarios relogio`, `horarios fusos` |
| Reinício durante a coleta e recuperação | `p0 conjunto reinicio`, `p0 rug reinicio`, `p0 carteiras reinicio`, `aprendizado retomada` |
| Nenhuma informação futura | `aprendizado futuro`, `p0 conjunto sem futuro` |
| Shadow sem capacidade | `rpc rejeitados casos`, `rpc rejeitados ritmo` |
| Memória, CPU, disco e requisições | `--consumo`, `p0 rug recursos`, `p0 carteiras custo`, `aprendizado consumo` |

**Defeitos achados ao juntar as frentes e no Windows:** o fechamento de um estudo com defeito podia derrubar o programa no Windows depois de a janela sumir (corrigido, com teste); dois testes usavam o mesmo nome, o que impedia compilar o conjunto; e um indicador calculado logo depois de uma decisão podia entrar na amostra dela quando os dois tinham a mesma hora. O relógio do Windows anda em passos de até 16 ms, então a hora igual não prova a ordem. Agora a amostra só aceita o que tem hora anterior. Foi reproduzido com um relógio de passos de 15,6 ms, em que os testes de aprendizado e da rodada passam depois da correção.

## 7. Comparação com a 526

Tudo nesta seção foi repetido depois das correções, sobre o conjunto das quatro frentes.

- **Decisões:** 84.076 linhas de `--decisoes` idênticas no Linux: 12.000 tokens em quatro carteiras, 20.000 contas de custo e 1.954 operações. A mesma comparação roda no Windows contra a `main` compilada na hora, e o resultado do commit final está na descrição do PR 34.
- **Com todos os estudos ligados** e uma cadeia simulada que mente, cai e recusa, as mesmas linhas. O acelerado do teste deixa os estudos fazerem poucas consultas nele, então o isolamento da rede é provado à parte, em `p0 conjunto acesso proprio`: nenhuma fonte do motor recebeu pedido novo.
- **Código de decisão:** mudaram `13`, `14` e `15`, que leem a cadeia. O hash foi de `e40193a7311eaaef` para `10463bed6ef8e08c`, com prova registrada. A única diferença é que uma recusa definitiva chega ao motor cerca de 1,4 s antes, porque deixou de ser repetida.
- **Atualização ensaiada** com o código publicado da 526 e dados fictícios: caixa, posição e operações iguais, os eventos do histórico permanente preservados byte a byte, com os novos no fim, e a mesma coorte. Um trecho seguido de 10 horas continuou contando depois da troca, e a observação somada também. Com outros parâmetros, a coorte muda, como deve. Fechamento forçado encerra o trecho e mantém os dados, também como deve.
- **Volta para a 526:** abre os mesmos dados e ignora a pasta nova. O trecho seguido de 72 horas recomeça, porque a 526 não conhece a prova de compatibilidade. A observação somada continua.

**Limite:** entradas fixas não provam igualdade no tempo da rede real.

## 8. Desempenho e armazenamento

120 minutos de uso simulados em tempo acelerado, com 60 tokens a cada varredura, já com as correções. Compara as três situações entre si e não mede um dia real. A tabela é do Linux. A do Windows, no commit final, está na [descrição do PR 34](https://github.com/ozkauan/bnb-intelligence-agent/pull/34).

| Situação | Ciclo médio | Pior ciclo | Processador | Memória a mais | Disco | Consultas |
|---|---|---|---|---|---|---|
| Tudo desligado | 1,70 ms | 94,4 ms | 2,5 s | 1,0 MB | 2 KB | 0 |
| Como entregue | 1,79 ms | 66,5 ms | 2,8 s | 0,4 MB | 186 KB | 0 |
| Tudo ligado | 2,01 ms | 61,9 ms | 3,1 s | 0,5 MB | 187 KB | 27 |

O pior ciclo do primeiro caso inclui o aquecimento do programa. Com o tempo acelerado, os estudos fazem poucas consultas, então o custo delas está na tabela seguinte, com os limites de cada frente.

Medidas de cada frente:

| Recurso | Como entregue | Tudo ligado |
|---|---|---|
| Requisições a mais | Nenhuma | Até 35 perguntas por minuto em cada um dos três nós e 20.000 por dia no total |
| Memória | Cerca de 2 MB com 360 amostras, mais até 20 MB de qualidade e rejeitados no limite | Até cerca de 24 MB do acesso, 14 MB de dossiês e 4 MB do vigia, nos limites |
| Disco em `estudos-cadeia` | Estimativa de 1,3 MB por dia. Limites de 480 MB em dados e 48 MB em acesso | Mais 80 MB de dossiês, 11 MB de endereços e 20 MB de risco, no máximo |

**Pacote:** cerca de 2.023.000 bytes dos 2.097.152 aceitos pelos atualizadores instalados. As duas rodadas de correção custaram cerca de 43 mil bytes, e **sobram cerca de 74 mil, menos do que uma frente do tamanho das desta rodada,** que usam de 74 a 113 KB cada. A próxima rodada de código precisa tratar disso primeiro.

## 9. Riscos e limitações

1. **Primeiro contato com a rede real.** Limites, formatos e atrasos dos nós vêm da documentação e de respostas gravadas. Podem ser diferentes.
2. **Detectar não é evitar.** Nas cotações, o aviso chega junto com a queda. Só a auditoria da LP pode informar antes, e o efeito dela ainda não foi medido.
3. **Cota curta.** Um token novo leva de 2 a 3 minutos e meio só para as carteiras. Com tudo ligado, muitos ficam sem leitura, e isso aparece como falta.
4. **Grupos e insiders são hipóteses.** Zero encontrado não quer dizer que não exista.
5. **Coleta ligada por padrão.** Só escuta, mas grava em disco. Pode ser desligada em Configurações.
6. **Tamanho do pacote,** no item 8.
7. **As 72 horas.** A continuidade foi ensaiada com dados fictícios, não no computador do Kauan.
8. **Dois operadores não são certeza.** O programa compara o endereço dos nós. Se duas empresas usassem o mesmo servidor por trás, a concordância valeria menos do que parece.

## 10. O que vem desligado

Acesso experimental à BNB Chain; auditoria da liquidez; vendas efetivas; alerta de colapso; bundles, insiders e snipers; criadores e financiadores; cobertura ampliada do Shadow; e o estudo das saídas, que já existia. `StrictBlocks` está desligado e sem opção na tela. **Vem ligada** só a base de dados para aprendizado, que não consulta a rede.

## 11. Como ativar, depois de publicada

1. Exporte o diagnóstico e copie a pasta de dados.
2. Em **Configurações › Estudos de segurança e dados**, ligue **Acesso experimental à BNB Chain** e **Auditoria da liquidez**. Deixe as outras desligadas.
3. Depois de algumas horas, abra **Laboratório › Segurança e dados › Acesso à cadeia**. Confira se há respostas, limites recebidos e atraso dos nós.
4. Compare à mão alguns tokens com um explorador, em **Investigador › Risco e cadeia**.
5. Se estiver certo, ligue **Alerta de colapso** e **Vendas efetivas**. Um dia depois, **Bundles** e **Criadores**. A **Cobertura ampliada** por último.
6. Para parar, desligue a opção. As posições e as regras não dependem dela.

Ligar ou desligar um estudo não muda a coorte nem as 72 horas.

## 12. Recomendação

1. **Revisar o PR 34** e, se aprovado, publicar com tudo desligado, sem somar outra mudança.
2. **Coletar por duas a quatro semanas** com a ativação gradual acima, e conferir 30 tokens à mão contra um explorador.
3. **Próxima rodada de código: separar o motor da tela** (etapas N1 e N2 do [plano](docs/memoria/CLOUD.md)) e abrir espaço no pacote. Não custa nada e prepara o servidor.
4. **Depois da coleta,** medir se LP livre, zero vendas e grupos separam os colapsos dos demais, em período reservado. Só então discutir um filtro.
5. **Não** treinar modelo, não abrir outra rede e não mexer em stops com os dados atuais.

## 13. Rodada corretiva de 29/12/2026

A revisão independente do ChatGPT sobre `0fcc758` apontou oito itens e **não** autorizou a publicação. Cada ponto foi conferido no código revisado antes de ser corrigido. As tabelas completas, com causa, impacto e teste de cada um, estão nos relatórios de cada frente. Regras do motor, entrada de US$ 5 e `StrictBlocks` não mudaram.

| Item | Resultado | O que acontecia | O que mudou | Teste |
|---|---|---|---|---|
| 1. Colapso e memória de criadores | **Confirmado** | Com um só operador, o quadro dizia "colapso confirmado", a classe de risco mudava e a memória permanente guardava o colapso, mesmo se o segundo discordasse | Seis situações separadas: suspeita, um operador, dois de acordo, divergência, segundo sem resposta e impossível verificar. Só dois operadores diferentes que concordam geram a leitura `colapso_confirmado_utc`, única prova aceita pela memória, pela classe e pelo aprendizado. A hora da primeira evidência e a da confirmação ficam em campos próprios | `p0 rug operadores`, `p0 carteiras colapso`, `p0 conjunto confirmacao` |
| 1. `saida_possivel` | **Confirmado** | Continuava publicada depois da discordância | Desconhecida até os dois concordarem | `p0 rug operadores` |
| 2. Preço extremo isolado | **Confirmado** | Um preço de 20 vezes no fechamento virava +1900% nos cinco horizontes | O horizonte espera uma segunda leitura que concorde. Sem ela não há retorno em nenhum arquivo. A suspeita e a hora da confirmação ficam registradas | `aprendizado extremo` |
| 3. Pesos | **Confirmado** | Uma amostra futura, que ficou fora, baixava um peso de 1 para 0,5 | O peso conta só o grupo dentro da mesma parte, e excluída pesa zero. Os grupos são formados em ordem de tempo | `aprendizado divisao`, `aprendizado corte congelado` |
| 4. Relatório de prontidão | **Confirmado** | Excluídas entravam nas estatísticas | Treino e validação em seções próprias. Excluídas e teste mostram só quantidade e motivo | `aprendizado partes` |
| 5. Vendas com leitura incompleta | **Confirmado** | Zero vendas era publicado como lido na cadeia mesmo com blocos faltando | Três respostas: nenhuma no período completo, nenhuma na parte lida, impossível verificar. Só a primeira é zero | `p0 rug vendas cobertura` |
| 6. Hora em que se soube | **Confirmado** | O colapso recebia a hora da cotação, anterior à confirmação. Dossiês levavam a hora do começo da leitura | Cada fato leva a hora em que ficou conhecido. Ocorrência, consulta e conhecimento são campos separados | `p0 carteiras colapso`, `horarios bloco` |
| 6. Rede do nó | **Confirmado** | Nenhum nó provava ser da BNB Chain | `eth_chainId` igual a `0x38` antes de qualquer resposta valer, a cada dez minutos e depois de cada falha. No máximo 432 perguntas por dia, dentro da cota | `rpc rede` |
| 6. Hora do bloco | **Confirmado** | Bloco do futuro ou sem idade era aceito como atual | Os dois são recusados | `horarios bloco`, `p0 rug confirmacao` |
| 6. Nó atrasado na ponta e relógio local errado | **Refutado** | Nó mais de 30 s atrasado já era recusado, e a idade já vinha do relógio da rede. As durações do vigia usam um contador próprio | Nada no programa. Os casos ganharam teste, com o computador 190 s errado | `horarios bloco` |
| 7. Falha ao gravar | **Confirmado** | Resultado e contagem saíam da memória antes de o registro ser aceito | Só saem depois de aceitos, e a gravação é tentada de novo | `aprendizado falha de gravacao` |
| 7. Exportação incremental | **Confirmado** | Os cortes eram refeitos a cada exportação | `cortes.json` fixa os cortes de um estudo. Se ele sumir ou não servir, nada é escrito | `aprendizado corte congelado` |
| 7. Retirada inferida ou comprovada | **Confirmado** | Um só rótulo para os dois casos | "Inferida pelas reservas" e "comprovada por evento" separadas. Nas cotações, `inferido` | `p0 rug confirmacao`, `aprendizado colapso na cadeia` |
| 7. Os 90% de 2.012 casos | **Confirmado** | Pareciam prova de remoção de LP | Agora constam como inferência, e a hipótese é inconclusiva | |

### Conferência das frentes juntas

`p0 conjunto confirmacao` leva uma suspeita por todas as frentes, com o programa real: vigia, quadro, classe de risco, memória de criadores, gravação em disco, amostra e resultado de aprendizado. No código revisado ele falhava já na primeira resposta. Agora passa em oito situações: o primeiro operador errado; o segundo vendo o que o primeiro não viu; o segundo sem resposta; ninguém respondendo; o mesmo operador duas vezes; os dois de acordo; e reinício entre as respostas, com o segundo concordando ou discordando. Quando os dois concordam, também confere que antes da confirmação ninguém sabia dela, e que a volta posterior da liquidez não apaga o fato provado.

### Outros defeitos achados e corrigidos

- Queda à metade recebia a classe "colapso confirmado" e contava como colapso do criador. Pode ser uma venda grande.
- O que só a DEX Screener informou era somado ao que a cadeia confirmou. Agora fica em `criador_esvaziados_n`.
- Um colapso só era aprendido se chegasse outra cotação, e um pool morto pode não ter outra.
- Trocas que não puderam ser lidas eram ignoradas sem aviso.
- Um nó parado repetia por até 30 s a idade da primeira leitura.
- O Windows acusou duas falhas durante esta rodada. `horarios bloco`, em `a02e8d0`, era defeito da correção: a ordem das respostas vinha da hora do computador, que anda em passos de até 16 ms, e agora vem de um contador. `aprendizado falha de gravacao`, em `aa4779f`, era do teste, que dependia da velocidade do disco.

### Testes que mudaram de expectativa

Alguns testes desta mesma rodada descreviam o defeito e agora exigem mais. O peso de 0,5 passou a ser 1. Colapso com um só operador, na vigia, na classe e na memória, deixou de ser aceito. Zero vendas com o relógio atrasado passou a desconhecido, e a primeira evidência deixou de contar como confirmação. Nenhum arquivo de teste perdeu verificações, nenhum teste foi pulado ou apagado, e os que vieram da 526 não mudaram de expectativa.

### O que continua pendente

1. **Nada rodou com a rede real.** O comportamento dos nós, inclusive o do `eth_chainId`, foi provado só com respostas simuladas.
2. As duas leituras de um colapso podem ser de blocos diferentes. Se a liquidez voltar entre elas, o resultado é "operadores discordam".
3. O evento de retirada é lido em um operador só.
4. Um preço extremo confirmado mais de 5 minutos depois é marcado como parcial. Descartá-lo esconderia 92 quedas das 1.349 amostras medidas. Um estudo pode exigir só `observado`.
5. Se o relógio do computador estiver muito adiantado ao abrir, a memória de criadores esquece endereços vistos uma única vez. A cópia anterior do arquivo fica guardada.
6. Um colapso confirmado enquanto o estudo de criadores está desligado só é aprendido se a leitura ainda estiver no quadro.
7. Um colapso gravado antes desta rodada, sem o número de operadores, volta a desconhecido. A linha antiga não é apagada.

## 14. Segunda revisão independente, de 29/12/2026

A revisão de `0f8dce9` aceitou as correções anteriores e deixou cinco pontos. **Os cinco foram confirmados**, reproduzidos por teste no próprio `0f8dce9` e corrigidos no PR 34. Só mudaram arquivos dos estudos. Motor, coorte, entrada de US$ 5, `StrictBlocks` e padrões das opções continuam iguais.

Cada grupo de `tests/RevisaoP0.cs` foi executado nos dois códigos. A coluna "Antes" traz o que o código revisado respondeu.

| Ponto | Antes, no `0f8dce9` | Agora | Testes |
|---|---|---|---|
| 1. Preço extremo após a recuperação | No caso descrito, bruto −99,99%, líquido −100% e mínima −99,99% aos 15 min, herdada pelos horizontes seguintes | Bruto 0 e mínima 0. A suspeita de −99,99% e o colapso do minuto 3 continuam registrados | `aprendizado recuperacao` |
| 2. Limite temporal | Confirmação aceita 1 ms e 30 s depois dos 125 min | Aceita até o instante exato e recusada 1 ms depois, em todas as entradas | `aprendizado limite`, `limite coleta`, `limite janela` |
| 3. Cobertura das vendas | Com venda no último bloco e 1, 20 ou 40 blocos de atraso: zero, `Proven` | Desconhecida, dizendo quantos blocos faltam. A rodada seguinte encontra a venda | `p0 rug vendas ponta`, `p0 rug lp ponta` |
| 4. Cortes congelados | Datas inválidas, fora do período ou trocadas por outra válida eram aceitas, e a divisão era refeita | Exportação recusada, com o motivo, e nenhum arquivo da pasta muda | `aprendizado corte adulterado` |
| 5. Origem da saída estimada | Quando a segunda conta era a pior, saía com o bloco e a hora da primeira | Operador, bloco e hora de quem deu a conta escolhida | `p0 rug saida bloco` |

### 14.1 Preço extremo depois da recuperação

**Causa:** a memória de que houve um colapso servia também como prova de que o pool estava vazio agora. Além do caso descrito, ela fazia um pool recuperado aparecer como "pool sem liquidez" e, sem imposto conhecido, entrar como perda de 100% em uma linha do relatório.

**Regra de confirmação.** Uma queda extrema só vira resultado com uma destas evidências:

1. um segundo preço, ao menos 10 segundos depois, com perda de 90% ou mais;
2. o pool vazio nesta leitura e em outra ao menos 10 segundos antes, sem nenhuma leitura de liquidez recuperada entre elas, tendo começado a esvaziar antes da queda ou até 5 minutos depois.

O desaparecimento efetivo do pool continua valendo como perda, na primeira ou na segunda vez, com e sem reinício. Liquidez desconhecida não confirma. `colapso` e a sua hora são o fato histórico. `saida` descreve a situação naquele horizonte. Pool que esvazia mais de 5 minutos depois de um preço isolado deixa aquele preço como desconhecido.

### 14.2 Limite de 125 minutos

**Causa:** só a passagem de um segundo fechava a amostra, e o que chegava antes dela no mesmo segundo entrava. Isso também acontecia no fim de cada janela: uma cotação posterior mudava máxima, mínima e colapso do horizonte já encerrado.

**Agora** cada entrada confere a hora: cotação, pool vazio, recusa, ausência, alerta do contrato e prova da cadeia. A cotação fecha primeiro as janelas que terminaram antes dela. Salto do relógio ou suspensão é percebido antes de aplicar o que chegou. A leitura da base recusa registros com informação posterior ao limite, venham de onde vierem.

**Cortes:** fica fora a amostra cujos 125 minutos terminam no corte ou depois. Por isso nenhuma confirmação tardia leva informação da validação ao treino, nem do teste à validação. Testado 1 ms antes, no instante e 1 ms depois dos dois cortes.

### 14.3 Cobertura das vendas

Os 40 blocos continuam só como atualidade: decidem se vale repetir a consulta já. Zero comprovado exige todos os blocos até a ponta. O teste cobre 0, 1, 20, 40 e 41 blocos, com e sem venda, e confere que completar não custa mais pedidos do que a primeira leitura. **O mesmo defeito existia em "nenhuma retirada de LP"** e foi corrigido junto.

**Consequência:** quando o nó dos eventos vier atrás da ponta, "sem venda" ficará desconhecido e a classe poderá dizer "dados insuficientes". Com que frequência isso acontece só se saberá na rede real.

### 14.4 Cortes congelados

Tudo é lido e comparado antes de tocar em qualquer arquivo: formato exato das datas, ordem, igualdade com o manifesto anterior, selo sobre o conteúdo, período das amostras congeladas e existência de uma amostra na hora exata de cada corte. Manifesto cortado que ainda diz que havia cortes também impede a exportação sem eles. Perder só o manifesto não bloqueia: os cortes certos são mantidos.

**Limite:** o selo encontra alteração acidental ou manual, e não é assinatura. Quem refizer selo e manifesto, escolhendo a hora de outra amostra real, não é percebido.

### 14.5 Origem da saída estimada

O caso guarda operador, bloco e hora da conta escolhida, inclusive no arquivo e no `risco_alertas.csv`, em três colunas novas no fim. Testado com a primeira pior, a segunda pior, contas iguais, uma delas ausente, discordância e reinício entre as respostas e no fim.

### 14.6 Validação

| Verificação | Resultado |
|---|---|
| Suíte no Linux | 338.122 verificações em 243 grupos, 0 falhas. O vídeo com som só é verificado no Windows |
| Grupos da P0 com o relógio em passos de 16 ms, como no Windows | 81 grupos, 0 falhas |
| `--decisoes` contra a 526, de fábrica e com todos os estudos ligados | 84.076 linhas idênticas nos dois casos |
| Migração da 526, com dados fictícios | Caixa, posição, coorte e trecho contínuo de 10 horas preservados. O histórico anterior continua byte a byte no começo do novo. Parâmetro trocado abre outra coorte. A volta à 526 recomeça só o trecho contínuo |
| Exportação incremental | Acrescenta só o novo e mantém a divisão, com e sem o manifesto |
| Consumo no Linux, por ciclo da tela | 1,85 ms em média com tudo desligado, 1,95 ms como entregue e 2,20 ms com tudo ligado. Consultas: 0, 0 e 28 em 120 minutos simulados |
| Windows, pacote final e consumo no Windows | No [PR 34](https://github.com/ozkauan/bnb-intelligence-agent/pull/34), para o commit final |

**Teste que mudou de expectativa:** em `p0 rug vendas cobertura`, 20 blocos de atraso contavam como leitura completa. Era a tolerância apontada no ponto 3, e agora o teste exige o contrário. Nenhum teste foi apagado ou pulado.

**Continua pendente:** nada rodou com a rede real, e os números de quedas confirmadas tarde (seção 13) foram medidos antes desta regra. Os demais limites da seção 13 continuam valendo.
