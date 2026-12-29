# Rodada P0: segurança on-chain, prevenção de rug pulls e base para aprendizado

28/12/2026, sobre a build 526. Relatório para a revisão independente. **Nada foi mesclado, publicado ou instalado, e não há número de build.** Segue só paper trading, com entrada de US$ 5, os mesmos stops, alvos, limites e parâmetros, e o J7 desconectado.

**Em uma frase:** o programa ganhou os instrumentos para medir rug pulls, carteiras ligadas e resultados futuros, tudo sem influenciar compras ou vendas. Nenhum deles rodou ainda com a rede real, então nada está provado sobre evitar perdas.

## 1. PRs e commits

| PR | Conteúdo | Commit |
|---|---|---|
| [34](https://github.com/ozkauan/bnb-intelligence-agent/pull/34) | **Integração final.** É o que deve ser revisado | O último do PR |
| [29](https://github.com/ozkauan/bnb-intelligence-agent/pull/29) | Contratos comuns, plano da nuvem e memória | `08c3ff1` |
| [31](https://github.com/ozkauan/bnb-intelligence-agent/pull/31) | Frente A, rug pull | `f7cd2b0` |
| [33](https://github.com/ozkauan/bnb-intelligence-agent/pull/33) | Frente B, carteiras | `906f1dd` |
| [32](https://github.com/ozkauan/bnb-intelligence-agent/pull/32) | Frente C, RPC, horários e Shadow | `7c7285f` |
| [30](https://github.com/ozkauan/bnb-intelligence-agent/pull/30) | Frente D, dados para aprendizado | `16c660e` |

Se for aprovada, entra por **um** merge do 34, depois de receber o número da build. Os outros são encerrados sem merge.

## 2. O que foi implementado

| Frente | Funciona hoje, no código e nos testes | Detalhe |
|---|---|---|
| A | Trocas lidas do evento do pool; quem controla a LP em V2 e V3; vendas de fato realizadas; vigia de colapso com confirmação por dois operadores; classe de risco com evidências, suspeitas e ausências separadas | [REVISAO-RISCO-RUG](REVISAO-RISCO-RUG.md) |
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
| Zero vendas indica rug pull | **Inconclusiva** |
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
| Suíte no Linux, em 12 partes, antes dos últimos ajustes de tela | 223 grupos, sem defeito do programa. Duas partes pararam por serem rodadas fora da raiz do repositório e passaram ao repetir |
| Windows em cada PR, no commit final | 29: 298.557 verificações. 30: 298.706. 31: 299.656. 32: 319.506. 33: 313.272. Nenhuma falha |
| O que o Windows apontou antes disso | `horarios quarentena`, na frente C: a troca de fuso simulada pelo teste não alcançava `DateTime.Now` no .NET Framework. O teste foi corrigido, e o programa não tinha defeito. `aprendizado janela`, na integração em `4178fb2` (335.523 verificações, 1 grupo com falha): defeito real, descrito abaixo. `saidas: reserva do agente`, em `79ea381` (335.431 verificações, 7 grupos com falha): corrida de um teste que já vinha da 526. O relógio de 500 ms da janela às vezes iniciava o estudo das saídas antes do teste, e os outros seis grupos falharam por herdar a recusa simulada. Com esse relógio a 5 ms, o teste antigo falha em 5 de 12 vezes e o corrigido em nenhuma de 12. As verificações dele não mudaram, e o programa também não |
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

- **Decisões:** 84.076 linhas de `--decisoes` idênticas no Linux: 12.000 tokens em quatro carteiras, 20.000 contas de custo e 1.954 operações. No Windows, contra a `main` compilada na hora, as mesmas linhas também são idênticas (`4178fb2`). O resultado do commit final está na descrição do PR 34.
- **Com todos os estudos ligados** e uma cadeia simulada que mente, cai e recusa, as mesmas linhas. O acelerado do teste deixa os estudos fazerem poucas consultas nele, então o isolamento da rede é provado à parte, em `p0 conjunto acesso proprio`: nenhuma fonte do motor recebeu pedido novo.
- **Código de decisão:** mudaram `13`, `14` e `15`, que leem a cadeia. O hash foi de `e40193a7311eaaef` para `10463bed6ef8e08c`, com prova registrada. A única diferença é que uma recusa definitiva chega ao motor cerca de 1,4 s antes, porque deixou de ser repetida.
- **Atualização ensaiada** com o código publicado da 526 e dados fictícios: carteira, posição e histórico iguais; mesma coorte; trecho seguido e observação somada continuam. Com outros parâmetros, a coorte muda, como deve.
- **Volta para a 526:** abre os mesmos dados e ignora a pasta nova. O trecho seguido de 72 horas recomeça, porque a 526 não conhece a prova de compatibilidade. A observação somada continua.

**Limite:** entradas fixas não provam igualdade no tempo da rede real.

## 8. Desempenho e armazenamento

Medido no Windows do GitHub, no commit `4178fb2`: 120 minutos de uso simulados em tempo acelerado, com 60 tokens a cada varredura. Compara as três situações entre si e não mede um dia real.

| Situação | Ciclo médio | Pior ciclo | Processador | Memória a mais | Disco | Consultas |
|---|---|---|---|---|---|---|
| Tudo desligado | 1,13 ms | 199,8 ms | 1,8 s | 0,8 MB | 2 KB | 0 |
| Como entregue | 1,08 ms | 59,8 ms | 2,0 s | 0,8 MB | 182 KB | 0 |
| Tudo ligado | 1,23 ms | 63,0 ms | 2,1 s | 1,0 MB | 182 KB | 28 |

O pior ciclo do primeiro caso inclui o aquecimento do programa. Com o tempo acelerado, os estudos fazem poucas consultas, então o custo delas está na tabela seguinte, com os limites de cada frente.

Medidas de cada frente:

| Recurso | Como entregue | Tudo ligado |
|---|---|---|
| Requisições a mais | Nenhuma | Até 35 perguntas por minuto em cada um dos três nós e 20.000 por dia no total |
| Memória | Cerca de 2 MB com 360 amostras, mais até 20 MB de qualidade e rejeitados no limite | Até cerca de 24 MB do acesso, 14 MB de dossiês e 4 MB do vigia, nos limites |
| Disco em `estudos-cadeia` | Estimativa de 1,3 MB por dia. Limites de 480 MB em dados e 48 MB em acesso | Mais 80 MB de dossiês, 11 MB de endereços e 20 MB de risco, no máximo |

**Pacote:** cerca de 1.980.000 bytes dos 2.097.152 aceitos pelos atualizadores instalados. **Sobram cerca de 117 mil bytes, o que comporta só mais uma frente do tamanho das desta rodada,** que usaram de 70 a 108 KB cada. A próxima rodada de código precisa tratar disso primeiro.

## 9. Riscos e limitações

1. **Primeiro contato com a rede real.** Limites, formatos e atrasos dos nós vêm da documentação e de respostas gravadas. Podem ser diferentes.
2. **Detectar não é evitar.** Nas cotações, o aviso chega junto com a queda. Só a auditoria da LP pode informar antes, e o efeito dela ainda não foi medido.
3. **Cota curta.** Um token novo leva de 2 a 3 minutos e meio só para as carteiras. Com tudo ligado, muitos ficam sem leitura, e isso aparece como falta.
4. **Grupos e insiders são hipóteses.** Zero encontrado não quer dizer que não exista.
5. **Coleta ligada por padrão.** Só escuta, mas grava em disco. Pode ser desligada em Configurações.
6. **Tamanho do pacote,** no item 8.
7. **As 72 horas.** A continuidade foi ensaiada com dados fictícios, não no computador do Kauan.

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
