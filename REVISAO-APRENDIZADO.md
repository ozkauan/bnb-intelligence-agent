# Base de dados para aprendizado (Frente D da rodada P0)

Atualizado em 29/12/2026, com a [rodada corretiva](#rodada-corretiva-de-29122026). Situação: **publicado na 527**. Base: contratos compartilhados da rodada (`docs/memoria/CONTRACTS.md`), sobre a 526.

O programa passa a guardar o que sabia no momento de cada oportunidade, rejeição, aprovação e entrada, e, em outro registro, o que aconteceu depois. **Nenhum modelo é treinado nem usado, e nada disto participa de compra ou venda.** A coleta vem ligada porque não faz nenhuma consulta: ela só escuta o que o programa já recebe. Pode ser desligada em Configurações.

## O que foi feito

| Parte | Arquivo |
|---|---|
| Esquema S2: 53 campos, com fonte, unidade e natureza (observado, calculado ou estimado) | `src/131-AprendizadoAmostra.cs` |
| Resultados em 5, 15, 30, 60 e 120 minutos | `src/132-AprendizadoResultado.cs` |
| Coleta, limites, retomada e contagem do que ficou de fora | `src/133-AprendizadoColeta.cs` |
| Conferência, divisão por tempo, exportação e relatório de prontidão | `src/134-AprendizadoDados.cs` |
| Ligação com a janela, em **Laboratório › Segurança e dados** | `src/135-JanelaAprendizado.cs` |
| Modo diário no arquivo do histórico, usado só por esta base | `src/18-Historico.cs` |

Fora desses, há uma linha em `33` e uma em `84-JanelaRejeicoes`, para saber dos pools esvaziados, e o botão em `100-JanelaEstudosCadeia`. **Nenhum arquivo de decisão mudou:** o hash continua `e40193a7311eaaef`.

## Regras

**Amostra (A1).** Uma oportunidade é um pool por 125 minutos, o tempo que um resultado leva. Assim, duas oportunidades do mesmo pool nunca dividem o resultado. A primeira avaliação sempre entra. Depois, uma rejeição só entra se outro filtro recusou, com 5 minutos de intervalo e no máximo seis amostras por oportunidade. A aprovação entra uma vez e a entrada simulada entra sempre, com a posição, que a liga ao histórico permanente.

**Sem futuro.** Cada grupo de campos leva a hora em que o programa recebeu a resposta. O que chegou um instante depois do momento fica de fora inteiro. Os indicadores das frentes A, B e C vêm do quadro comum, só com o que já era conhecido. A conferência repete essas regras ao ler os arquivos.

**Dado ausente.** Cada campo tem valor ou o motivo da falta: não consultado, não enviado, falha, chegou depois ou valor inválido. Nunca zero.

**Resultado.** Bruto, líquido estimado com os custos do momento, máxima, mínima, quando ocorreram, liquidez, possibilidade estimada de saída e colapso.
- O estado é **observado**, **parcial** (houve mais de 90 segundos sem preço) ou **desconhecido**, com o motivo.
- Imposto desconhecido não dá líquido. O valor sem imposto fica em outro campo, como teto.
- **Colapso** é liquidez de até 10% da inicial em duas leituras seguidas, com ao menos 10 segundos, mesmo com o preço parado. É repetição da mesma fonte, e não prova na blockchain. Uma leitura só é suspeita.
- Preço dez vezes maior ou quase zero é só **suspeita** até uma segunda leitura, ao menos 10 segundos depois, concordar: até duas vezes de diferença na alta, perda de 90% ou mais na queda. Uma queda também é confirmada pelo pool vazio, só enquanto ele estiver vazio, em duas leituras, e se esvaziou antes dela ou até 5 minutos depois. Um colapso antigo, com a liquidez já de volta, continua registrado e não confirma nada. Sem isso não há retorno. Confirmado depois de 5 minutos, o resultado é parcial. O valor é o da primeira leitura, e as duas horas ficam registradas.
- `colapso` diz **inferido**: vem das cotações. `colapso_cadeia` diz **comprovado** só com a leitura `colapso_confirmado_utc` da Frente A, que exige dois operadores de acordo. Suspeita, um operador, divergência ou falha nunca viram resultado; como característica, mantêm o próprio nome e estado.
- **Limite de 125 minutos.** Cotação, confirmação, recusa, ausência, alerta e prova da cadeia só entram se ficaram conhecidos até esse instante, inclusive. Cada horizonte também fecha no fim da própria janela, mesmo que o programa estivesse parado. Um registro com informação mais tardia é recusado na leitura da base.
- Mudança do relógio acima de 30 segundos encerra o que estava aberto, com o motivo.

**Divisão (D2).** 60% treino, 20% validação e 20% teste, pela hora, nunca por sorteio. A amostra cujo resultado atravessa o corte sai. Contra vazamento entre partes:
- O mesmo contrato, criador ou financiador forma um grupo, e o grupo fica na parte em que começou. O que ele fez depois sai.
- Os períodos são lidos em ordem, e cada um só conhece a si e aos anteriores. Uma ligação descoberta depois não junta, não move e não repesa amostras antigas: só exclui a nova.
- Endereço comum a mais de 20 contratos é plataforma e não liga ninguém. Isso é decidido uma vez, no primeiro período em que ele aparece.
- Peso = 1 / amostras do grupo incluídas na mesma parte. O que está fora pesa zero e não divide o peso de ninguém.

**Exportação.** O botão acrescenta à pasta escolhida só o que é novo. São arquivos separados para amostras, resultados, indicadores, cobertura, divisão e dicionário, mais o manifesto e o relatório. Arquivo cortado faz tudo ser refeito, e o programa avisa. Uma pasta com linhas que o programa não tem mais nunca é refeita: a exportação recusa e nada muda. O pacote de diagnóstico leva só o relatório, sem amostras. Uma pasta é nova só quando não tem nenhum arquivo da exportação. A primeira exportação começa por um manifesto que diz isso.

**Cortes congelados.** Sem congelar, os cortes andam com os dados. Ao começar um estudo, a exportação grava `cortes.json` na pasta, uma vez, e as próximas mantêm os mesmos cortes, mesmo quando refazem os arquivos. Ele leva um selo sobre o próprio conteúdo. Antes de mudar qualquer arquivo, a exportação confere as datas, o selo, os cortes do manifesto anterior e se há amostra congelada na hora exata de cada corte. Se algo não confere, ou se ele sumiu, está ilegível ou é de outros registros ou regra, nada é escrito e o programa explica. Amostra registrada depois do congelamento com hora anterior ao corte, por relógio atrasado, fica fora.

**Relatório de prontidão.** Descreve quantidade, resultados, cobertura, ausências, vieses e limites. Separa resultados do treino, resultados da validação, excluídas (só quantidade e motivo), reservadas para o teste (só quantidade) e uma descrição geral da medição, sem retornos. Ele nunca declara que há dados suficientes.

## Rodada corretiva de 29/12/2026

Apontamentos da revisão independente do commit 0fcc758. Todos os desta frente foram **confirmados**, e nenhum afeta compra ou venda.

| Apontamento | Evidência no código revisado | Causa e impacto | Correção e teste |
|---|---|---|---|
| Item 2: preço extremo isolado fecha o horizonte | Preço de 20 vezes no fechamento: `observado`, bruto +1900% nos cinco horizontes | O horizonte fechava antes da segunda leitura. Um erro da fonte viraria o melhor retorno da base | O horizonte espera, inclusive ao reiniciar. `aprendizado extremo` |
| Item 3: amostra excluída muda o peso | Peso no treino cai de 1 para 0,5 com uma amostra futura, que ficou fora | O peso contava o grupo inteiro, e grupos e plataformas usavam todos os dados | Divisão D2. O teste que esperava 0,5 agora exige 1. `aprendizado divisao` e `corte congelado` |
| Item 4: relatório inclui excluídas | Quatro amostras que atravessam o corte levam os 5% melhores a +677% | O filtro só tirava a parte de teste | Seções separadas. `aprendizado partes`: extremos só em excluídas e teste não mudam o relatório |
| Item 7: resultado perdido | Leitura do código: o acompanhamento saía antes de `Store.Add`, cuja resposta era ignorada | Fila cheia, após longa falha do disco, perderia o resultado sem aviso | Sai só depois de aceito, e tenta de novo. `aprendizado falha de gravacao` |
| Item 7: contagem perdida | Idem: os contadores eram zerados sem conferir, e uma queda perdia a hora | A cobertura esconderia buracos | Zera só depois de aceita. Volta do andamento após uma queda, sem repetir |
| Item 7: exportação sem cortes fixos | A exportação sempre recalculava os cortes | Um estudo longo misturaria divisões | `cortes.json`. `aprendizado corte congelado` |
| Item 7: retirada inferida ou comprovada | O colapso das cotações era gravado como `sim` | Parecia prova | `inferido` e `comprovado` em campos diferentes, com dicionário. `aprendizado colapso na cadeia` |

**Prazo da confirmação, medido na sessão reproduzida (1.349 amostras):** com 5 minutos, 92 quedas extremas aos 30 minutos ficariam sem confirmação, e com 35 minutos, 88, porque a leitura seguinte só vem cerca de 90 minutos depois. Descartá-las esconderia os piores casos. Por isso o prazo vai até o fim do acompanhamento, com o estado parcial. Restaram 15 suspeitas aos 120 minutos, que ficam desconhecidas. Limite: entre as duas leituras ninguém viu o preço, e um estudo pode exigir só `observado`.

## Integridade da exportação, depois da 527

Itens D1 e D2 do roadmap. Implementado em branch, **não publicado**. Só `src/134-AprendizadoDados.cs` mudou, com o hash dos estudos. A regra continua D2 e o formato continua E2: uma pasta congelada pela 527 abre com os mesmos cortes, partes, grupos e pesos, e a 527 também abre a pasta depois.

| Item | Evidência na 527 | Causa e impacto | Correção |
|---|---|---|---|
| D1: cortes coincidentes. **Confirmado** | Vinte amostras em três horários, doze delas às 22:00: a pasta foi congelada com os dois cortes às 22:00, e a exportação seguinte a recusou | Os cortes eram as horas das amostras em 60% e 80%, sem conferir se eram diferentes. O estudo nascia inutilizável | Escolha dos cortes, abaixo |
| D2: manifesto lido como texto. **Confirmado** | Com `cortes.json` apagado e um espaço antes de `true`, a exportação seguiu, sem cortes congelados e sem aviso | A busca exigia um trecho exato. Sem o manifesto, a pasta era tratada como nova. O treino poderia mudar no meio do estudo | Conferência da pasta, abaixo |
| Tabela aberta em outro programa. **Confirmado**, achado nesta revisão | A exportação falhava depois de já ter alterado outra tabela | Os arquivos eram abertos e cortados um a um | Todos são abertos antes de o primeiro mudar |

**Escolha dos cortes.** Um corte é sempre a hora de uma amostra real, então amostras simultâneas nunca se separam.
- Se 60% e 80% servem, nada muda. Servem quando cada parte começa mais de 125 minutos depois da anterior.
- Se não servem, vale o par de horários que deixa mais amostras na menor parte, com o treino contado três para um.
- Se nenhum par serve, não há divisão, e o relatório diz que faltam horários diferentes.
- Só se congela com as três partes ocupadas. Antes de gravar, os cortes passam pela mesma conferência que a próxima exportação fará.

**Conferência da pasta.** O manifesto e o `cortes.json` são lidos campo a campo, com qualquer espaço ou ordem. Campo ausente, repetido, de outro tipo ou contraditório invalida o arquivo. Nada muda na pasta antes do fim da conferência.

| Situação da pasta | O que acontece |
|---|---|
| `cortes.json` íntegro, manifesto bom, ausente ou danificado | Continua com os mesmos cortes, e o manifesto é refeito |
| Sem `cortes.json`, e o manifesto ou o relatório indica um estudo | Recusa |
| Sem `cortes.json`, e o manifesto contradiz o relatório sobre o congelamento | Recusa |
| Sem `cortes.json` e sem prova de que não havia estudo | Recusa |
| Sem `cortes.json`, e o relatório prova que não havia estudo | Continua, ou refaz e avisa |
| Tabelas que não são as que o manifesto guardou | Todas são escritas de novo, a partir dos registros do programa, e a mensagem avisa |
| Tabelas com linhas que precisam ser refeitas, e faltam registros no programa | Recusa |
| Tabelas de outros registros, com alguma linha que o programa não tem | Recusa, também sem manifesto |
| Datas diferentes das do manifesto ou, sem ele, das partes da última divisão | Recusa |
| Manifesto de outra base, de outra regra ou anterior ao congelamento | Recusa |

**Testes:** `tests/IntegridadeExportacao.cs`, seis grupos na primeira entrega: cortes coincidentes (com 150 sorteios de horários), reabertos, válidos, manifesto, manifesto ausente e exportação interrompida. No código da 527, cinco falham. O sexto passa nos dois, porque prova que os cortes que já serviam não mudaram.

**Medidas no Linux:** dividir 50 mil amostras leva o mesmo tempo que na 527, cerca de 0,13 s. Na sessão real reproduzida, de 10,4 horas, a validação passou de nenhuma para 140 amostras.

**Limites**
1. Uma pasta que a 527 tenha congelado com cortes iguais continua recusada, porque nunca teve validação. É preciso escolher outra pasta.
2. O selo não é assinatura. Quem refizer o selo com a hora de outra amostra real, e também refizer ou apagar o manifesto e o relatório, não é percebido.
3. Sem o manifesto e sem o relatório, até uma pasta sem estudo é recusada. As amostras continuam no programa, e outra pasta resolve.
4. Com poucos horários, as partes podem ficar longe de 60, 20 e 20. O relatório mostra o tamanho de cada uma, e quem estuda decide se basta.
5. Queda durante a escrita das tabelas deixa a pasta incompleta até a próxima exportação, que a refaz.

### Revisão corretiva: tabelas e relatório

A revisão independente do commit 60f1e3c deixou dois apontamentos aqui. Os dois foram reproduzidos antes da correção.

**Tamanho menor no manifesto. Confirmado.** A conferência só recusava arquivo menor que o tamanho registrado. Com um tamanho menor que o verdadeiro, a tabela era cortada ali, a leitura seguia da sequência antiga, e a exportação dizia que o conteúdo anterior continuava valendo. Uma base de 40 amostras, com mais uma depois, em `amostras.csv`:

| Tamanho no manifesto | Antes: linhas inteiras, de 42 | Depois |
|---|---|---|
| Zero | 2 | 42 |
| Um byte | 0 | 42 |
| Metade | 20 | 42 |
| No meio de uma linha | 40, e uma emendada em outra | 42 |
| No fim exato de uma linha | 41 | 42 |

Em `resultados.csv`, com zero, ficavam 6 de 206 linhas.

- **Correção.** O manifesto guarda em `Tabelas` um hash que cobre a sequência, o primeiro e o último registro, o tamanho e os bytes de cada tabela até esse tamanho. Ele é conferido com os arquivos já abertos, sem que outro programa possa escrever neles, e antes de qualquer corte. Se algo não confere, tudo é escrito de novo, e a mensagem avisa.
- **Exportação interrompida.** Bytes depois do ponto confirmado não entram no hash. São descartados, e só o que é novo é escrito, como antes.
- **Pasta da 527.** O manifesto dela não tem essa prova. A primeira exportação refaz as tabelas uma vez, com os mesmos cortes, e as seguintes voltam a acrescentar. A 527 abre a pasta depois. O formato das tabelas não mudou.
- **Custo.** Com 20 mil amostras e 48 MB de tabelas, no Linux: 62 a 68 s antes e 65 a 66 s depois ao acrescentar, 70 s e 71 s na primeira exportação. Refazer uma pasta da 527 levou 96 s, uma única vez. Quase todo o tempo é a leitura dos registros. O pico de memória ficou em 92 a 97 MB nos dois, porque o hash lê blocos de 64 KB.

**Refazer com registros incompletos. Confirmado,** achado na conferência desta correção. Com um dia apagado ou uma linha ilegível nos registros do programa, refazer trocava a tabela boa por uma menor, e as linhas que só existiam na pasta se perdiam.

- **Correção.** Os registros são numerados sem salto. Se falta um número, ou se o último registro da exportação anterior não está mais lá, uma tabela que já tem linhas não é refeita, por nenhum motivo: a exportação recusa antes de escrever e orienta a usar outra pasta. Um estudo pode seguir em outra pasta só com a cópia do `cortes.json`, se as amostras dos cortes ainda existirem.
- **Perda total, corrigida na revisão da 528.** Se todos os registros se perdiam, a base nova começava do número 1, sem salto, e a pasta antiga era refeita só com ela. Agora, quando o manifesto não prova que a pasta veio dos registros atuais, cada linha das tabelas precisa existir no programa. Registros que voltaram em outra ordem continuam podendo refazer a pasta, porque nada se perde.
- **Não muda:** pasta nova, pasta com as tabelas conferidas, e registros cuja última linha ficou pela metade em uma queda, porque ela nunca foi exportada.

**Manifesto e relatório em contradição. Confirmado.** O relatório só era lido quando o manifesto não servia. Sem `cortes.json`, um manifesto com `CortesCongelados` em falso, ou o manifesto verdadeiro de antes do congelamento, bastava para o estudo virar provisório sem aviso.

- **Correção.** O manifesto que diz não haver estudo só vale se o relatório disser o mesmo. Se o relatório diz que os cortes estão congelados, a exportação recusa e explica a contradição. Se o relatório falta ou está cortado, também recusa, porque ele é sempre escrito antes do manifesto. A exceção é o manifesto que abre uma pasta nova, que existe antes do relatório.
- **Com `cortes.json` íntegro,** o estudo continua e o manifesto é refeito, também quando ele é o antigo. Nesse caso os cortes são conferidos com a última divisão.

**Testes:** grupos `aprendizado tabelas`, `aprendizado relatorio e manifesto` e `aprendizado registros incompletos`. Os três falham no código de antes. O último cruza seis danos nos registros com seis tipos de pasta, com e sem estudo, e confere que nenhum arquivo mudou. O primeiro confere as quatro tabelas byte a byte contra uma exportação completa, em seis tamanhos, com e sem estudo, e ainda conteúdo trocado, sequência trocada, bytes a mais e manifesto da 527.

**Limites**
1. Sem um manifesto legível, a perda só do fim dos registros não é percebida, porque nada diz até onde a pasta ia. Falta no começo ou no meio é percebida sempre.
2. O hash acha erro, troca e corte, não quem altere a tabela e refaça o hash.
3. Se `cortes.json` sumir e o manifesto e o relatório forem trocados juntos pelos de antes do congelamento, os dois concordam, e a pasta parece provisória. Copiar a pasta inteira evita isso.
4. Quem apagar o relatório de uma pasta sem estudo terá a exportação recusada nela. As amostras continuam no programa, e outra pasta resolve.

## Hipóteses

| Hipótese | Resultado | Evidência |
|---|---|---|
| A coleta pode funcionar sem nenhuma consulta nova | **Confirmada** | Teste com contagem de requisições: zero |
| Só escutar basta para todos os horizontes | **Refutada** | Em uma sessão real reproduzida, há preço em 63% dos casos aos 5 min, 27% aos 15, 75% aos 30, 26% aos 60 e 73% aos 120 |
| Ignorar os resultados desconhecidos distorce a base | **Confirmada em parte** | Na mesma sessão, os pools sem preço em 60 min começaram com liquidez mediana menor. Uma sessão só |
| A coleta não muda decisões | **Confirmada** | 84.076 linhas de `--decisoes` iguais às da 526 |
| Pools vazios chegam pelas cotações comuns | **Refutada** | Vêm em uma lista à parte. Sem a ligação nova, os piores casos sumiriam |
| Os dados já bastam para treinar | **Inconclusiva** | A base começa vazia, e uma sessão não cobre dias nem mercados diferentes |

## Consumo medido

Medido no Linux, com uma sessão real de 10,4 horas reproduzida no próprio coletor.

| Recurso | Medida |
|---|---|
| Requisições | 0 |
| Tempo na tela | 0,3 ms por segundo em média, 45 ms no pior caso |
| Memória | Cerca de 2 MB com 360 amostras abertas |
| Disco | 5,7 MB em 10,4 horas, ou 0,6 MB compactado. Estimativa de 1,3 MB por dia, mais quando os outros estudos estiverem ligados |
| Limite | 480 MB. Ao chegar nele, a coleta para e avisa. Nada é apagado |
| Leitura para o relatório | Cerca de 0,6 ms por registro, em segundo plano, com pausa proporcional ao tamanho |
| Código | 89 KB dos 90 KB reservados |

## Testes

`tests/Aprendizado.cs`, com dados inventados, em dezesseis grupos: os onze da primeira entrega e, desta rodada, preço extremo, corte congelado, partes, falha de gravação e colapso na cadeia. Cobrem API indisponível, relógio incorreto, queda durante a coleta, estado ilegível, linha cortada, dia apagado, colapso com preço congelado, LP sem informação, falta de vaga e características sem futuro. Para rodar: `Testes.exe --so aprendizado`. Para preparar os arquivos fora do programa: `Testes.exe --aprendizado <cópia da pasta> <destino> [congelar]`.

## Limites

1. Aos 15 e 60 minutos falta preço em quase três de cada quatro casos. Melhorar isso exige consultas, que dependem da cota da Frente C e continuam desligadas.
2. Entre duas leituras o preço não foi visto. Máxima e mínima são as observadas.
3. O líquido é estimado para o valor configurado. Não prova que a venda seria aceita.
4. Só há tokens que o programa encontrou. Curvas e pools sem liquidez são contados, sem amostra.
5. Quando várias carteiras avaliam o mesmo token, a amostra guarda as que reavaliaram naquele momento, e não todas.
6. Bundles, insiders, snipers, LP real e histórico de criadores aparecem só quando as frentes A e B os colocam no quadro.
7. Contratos sem criador conhecido contam como independentes, embora possam estar ligados.
8. Com meses de dados, o relatório leva minutos para ser refeito.
9. A prova na cadeia só existe com o estudo da Frente A ligado, e ele vem desligado. Vazio não quer dizer que não houve retirada.
10. Se o programa cair com o disco em falha, o que esperava na memória volta do último andamento gravado, com lacuna.
11. Voltar à 526 não apaga nada: ela apenas ignora a pasta `estudos-cadeia/dados`.
