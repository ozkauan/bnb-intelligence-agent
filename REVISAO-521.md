# V7.3, Build 521: auditoria e correção estrutural

Documento de entrega para revisão independente. Base: build 520 (`20729a8`). Continua somente paper trading.

**Mesclar este PR na `main` publica a build 521 para os usuários.** O PR fica aberto até o Kauan decidir.

O motor continua `V7.3`: nenhuma regra, limite, ordem de verificação ou fórmula de resultado mudou. O diagnóstico original foi lido, mas não está no repositório, que é público. Aqui aparecem só contagens e conclusões.

O texto abaixo já inclui a segunda rodada, feita depois da revisão independente do PR 8. O que mudou nela está na **seção 4**. A terceira rodada, sobre a validação operacional, está na **seção 5**.

## 1. Pontos da auditoria do ChatGPT

"Confirmado" quer dizer que o ponto foi refeito a partir dos registros originais e do código, não apenas lido no relatório.

| Ponto | Veredito | Evidência |
|---|---|---|
| QNTS com criador em 100% e em 0% | Confirmado, causa diferente da sugerida | Não é erro de conversão de percentual, de decimais nem troca de pool. Ver 2.1 |
| Cobertura de 100% com liquidez zero e market cap desconhecido | Confirmado | A conta antiga media só parte dos campos e não olhava a qualidade |
| 23 registros esperando Top EOA que nunca viria | Confirmado | São 23 registros de 7 contratos, todos com criador em 100% e limite de 10%. A consulta já não era feita, mas a tela dizia "aguardando" |
| Funil de 65 tokens pouco explicado | Confirmado | Ciclo 21, com 65 contratos: 17 reprovados e 48 sem dados. A divisão está logo abaixo da tabela |
| 82 eventos de RPC, 19 parciais e 8 vazios | Confirmado, mas não são falhas | Os 19 parciais são campos opcionais do contrato (`owner()`, `paused()`) que muitos tokens não têm. Os 8 vazios são buscas de eventos com zero resultados |
| Custos de GMC e 美绵绵 | Confirmado | 19 e 60 leituras refeitas, diferença máxima de 4e-15. Ver 2.5 |
| Carteira do cabeçalho confusa | Confirmado | O cabeçalho mostrava a carteira manual, e o cartão do agente, a carteira em uso |
| 31 de 35 configurações cortadas em 1.500 caracteres | Confirmado | Também havia 13 células cortadas na classificação de holders |
| 251 tentativas ignoradas pelo Shadow | Parcial | O número conta tentativas, não oportunidades. As vagas estavam todas ocupadas por estudos herdados de sessões anteriores |
| Intervalo de cerca de 60 s entre ciclos | Confirmado, causa identificada | Uma auditoria manual ocupou o programa no momento em que o ciclo começaria, e a vez era perdida |
| CPU ou memória altas | Descartado para a sessão analisada | CPU mediana de 0,82% e pico de 4,48%. Memória de 74 a 182 MB, com 219 MB durante a exportação |

**Divisão dos 48 do ciclo 21**, corrigida nesta rodada e conferida nos registros:

| Grupo | Contratos | Detalhe |
|---|---|---|
| Só pesquisa | 30 | 27 curvas Four.meme, 2 sem liquidez ou sem identificador de pool, 1 com identificador de 32 bytes |
| Sem dados de mercado | 14 | 13 sem volume, 1 sem momentum |
| Sem evidência do contrato | 4 | 2 sem Top EOA, 1 sem `cannot_sell_all`, 1 sem mint e blacklist |

A primeira versão deste documento somava aos 48 os 7 com volume abaixo do mínimo. Estava errado: eles pertencem aos 17 reprovados, junto com 5 por momentum, 3 por oportunidade e 2 por market cap.

## 2. Causas e correções

### 2.1 Criador em 100%

**Hipótese mais provável:** a GoPlus devolve uma leitura antiga, de quando o criador ainda tinha tudo. A resposta dela não traz a data da leitura, então isso não foi provado. O que os registros mostram: em todas as sessões analisadas, 2.235 de 3.440 auditorias vieram com 100%, em 501 contratos, quase todas com 0, 1 ou 2 holders informados. Em 11 tokens uma consulta posterior caiu de 100% para 0%. No QNTS, a GoPlus informava 1 holder enquanto o par já tinha entre 16 e 29 compras, e o RPC mostrou criador em 0%. Compras não são compradores: podem vir da mesma carteira.

O inverso também vale: criador em 0% com 0 ou 1 holder veio 314 vezes e é igualmente pouco confiável.

**Correção:** cada campo crítico mostra fonte, valor recebido, valor usado, hora, validade, bloco, estado e motivo, em **Investigador › Origem e conferência**. As duas leituras aparecem lado a lado com a regra de comparação. Cada linha tem fonte, hora, bloco e endereço próprios. Só a leitura do RPC contra a da GoPlus é chamada de **contradição**; um padrão improvável dentro da mesma fonte é chamado de **suspeita**. Nos dois casos **o bloqueio continua**. Zero, ausente, inválido, vencido e divergente são estados diferentes.

### 2.2 Holders

A tela só conhecia o primeiro motivo. Agora lista todos os bloqueios conhecidos, na ordem do motor, e a leitura de holders tem estado próprio: em processamento, agendada, esperando limite da API, indisponível, dispensada, contrato reprovado, dados insuficientes ou dados contraditórios.

### 2.3 Cobertura e indicadores

Sete indicadores separados, sem nota única. A conta de cada um aparece ao passar o mouse.

| Indicador | Conta |
|---|---|
| Cobertura | Campos críticos recebidos ÷ campos críticos que se aplicam ao token |
| Qualidade | Campos sem erro nem contradição ÷ campos recebidos |
| Atualidade | Consultas dentro da validade ÷ consultas feitas (2 min para cotação, 5 min para auditoria) |
| Consistência | Comparações em que as fontes concordam ÷ comparações possíveis |
| Segurança do contrato | Reprovado, contraditória, suspeita, incompleta ou sem alerta. "Sem alerta" não significa seguro |
| Negociação | Possível só com pool negociável, preço e liquidez acima de zero, cotação recente e venda liberada |
| Elegibilidade | Decisão do motor, com o motivo |

### 2.4 Funil

**Agente › Funil do ciclo** tem 27 classes. Cada token fica em uma só, e a soma é igual ao total avaliado. A tabela mostra em colunas separadas a **primeira regra que parou**, sempre igual à do motor, e **o que definiu a classe**, quando a primeira só esperava um dado e outra já reprovava. Posições, filas e confirmações ficam em "Já na carteira ou na fila", fora dos aprovados. A tela abre no fechamento do último ciclo, que não muda, e pode passar para "Agora, ao vivo".

### 2.5 Custos

| | GMC | 美绵绵 |
|---|---|---|
| Alta necessária para empatar | 6,2419% | 13,4932% |
| Melhor resultado bruto | 1,2308% | 11,8533% |
| Melhor resultado líquido | −4,7728% | −1,4579% |

As duas posições nunca chegaram a ficar positivas depois dos custos, que explicam 34,6% da perda somada. Nenhum erro foi encontrado nas fórmulas.

**Correção:** **Portfólio › Custos** mostra o empate como indisponível quando a venda está bloqueada e o valor ainda não voltou, e separa gas, taxa da DEX, impostos, desvio e impacto, antes da simulação, durante a posição e depois de encerrada. Operações anteriores à 521 não têm esse registro e aparecem como desconhecidas, sem estimativa retroativa.

### 2.6 Fontes, HTTP 200 vazio e RPC

As falhas reais estavam em outro lugar: 228 timeouts do Honeypot.is e 79 respostas 429 da GeckoTerminal, somando todas as sessões. **Diagnósticos › Fontes** mostra, por fonte, consultas, taxa de resposta, taxa de resposta útil, média, mediana, P95, parciais, vazias, sem conteúdo, erros HTTP, uso de cache e última resposta válida. Uma resposta HTTP 200 sem o conteúdo esperado conta como "sem conteúdo", não como sucesso. Mediana e P95 usam as últimas 512 respostas de cada endpoint, reunidas por fonte. Nenhuma consulta nova foi criada.

### 2.7 Carteiras

O cabeçalho dá nome à carteira exibida e, quando ela não é a do agente, mostra também o resultado do agente. Sair da ordem manual devolve a carteira anterior. **Portfólio › Resultados** separa sessão, dia, histórico, versão do motor e estratégia. Nenhum limite de risco é reiniciado por atualização.

### 2.8 Diagnóstico

- Configuração gravada inteira, com versão do formato, tamanho e hash. A leitura identifica registros cortados, ilegíveis ou alterados.
- Registros antigos cortados não podem ser recuperados pelo JSON, mas a coluna `config_key` guarda os parâmetros do motor completos.
- A exportação trabalha em uma cópia temporária: limpa credenciais e fórmulas em CSV, JSON e TXT, inclusive de sessões antigas e de arquivos compactados, lê tudo de novo e só então cria o ZIP. Os originais não mudam.
- Um arquivo que ainda pareça ter credencial, ou que não possa ser limpo, fica fora do ZIP com aviso. Se nem isso resolver, a exportação para. O valor encontrado nunca é registrado.
- `integridade.txt` e `integridade.json` listam o que foi limpo, neutralizado ou deixado de fora.
- Se os registros param por falta de espaço, voltam quando a compactação libera espaço. Se param por erro de gravação, voltam só depois de uma gravação real funcionar. A configuração pendente é gravada na volta, e cada lacuna entra em `lacunas.csv`.

### 2.9 Shadow

Tentativas, contratos únicos sem vaga, repetições, herdados, iniciados na sessão e simuláveis aparecem separados. A tela avisa que uma alta posterior não é lucro perdido e que a amostra não representa todas as rejeições. O limite de vagas não mudou.

### 2.10 Teste de 72 horas

**Diagnósticos › Estabilidade** separa três coisas: recorde histórico de tempo aberto, com a build que o fez; tempo aberto da sessão; e **validação operacional da build atual**. Uma build nunca herda a validação de outra.

A validação exige 72 h seguidas com os serviços funcionando. Compra ou venda não é exigida. Os prazos estão na seção 5. Início, fim, totais e motivo da parada são do próprio trecho, não da hora cheia, e saem na tela, no relatório e em `estabilidade_validacoes.csv`.

**Problema encontrado fora da lista:** uma sessão de 67 minutos gerou cerca de 14 MB de registros. Nesse ritmo, 72 h chegariam perto do limite de 1 GB, a partir do qual os registros param. Arquivos já fechados agora são compactados, com conferência do conteúdo antes de apagar o original, e a tela mostra a projeção de espaço.

**Ciclos:** um ciclo adiado por auditoria manual agora começa assim que ela termina. Ciclos com mais de 45 s de intervalo contam como atrasados.

## 3. Defeitos que mudariam decisões: só documentados

Não foram corrigidos porque alterariam quando o agente compra. O Kauan decidiu que as regras de entrada e a quarentena de liquidez ficam para a próxima build, com coorte nova e testes próprios.

1. **Percentual do criador sem validação de faixa no motor.** Um valor negativo passaria pelo limite de concentração. Nenhum caso foi visto nos registros. A tela já marca como inválido e contraditório.
2. **A leitura do RPC não desfaz a contradição da GoPlus.** Um token com criador em 0% comprovado na blockchain continua bloqueado se a GoPlus disser 100%. É conservador, mas descarta tokens por um dado que pode ser antigo.
3. **Criador em 0% com 0 ou 1 holder é aceito pelo limite de concentração.** As demais regras continuam valendo.
4. **Estudos Shadow herdados podem ocupar todas as vagas** e impedir estudos novos na sessão. Mudar isso altera a amostra.

## 4. Segunda rodada: revisão do PR 8

Os seis pontos foram confirmados no código antes de corrigir. Nenhuma regra de entrada ou saída mudou.

| Ponto | Causa | Correção | Teste |
|---|---|---|---|
| 1. Exportação com conteúdo sensível | A conferência avisava, mas o arquivo saía no ZIP; sessões antigas e TXT não eram limpos | 2.8 | `521 exportacao limpa`: 13 marcadores em CSV antigo e atual, compactado, TXT e JSON. O ZIP final é reaberto e cada arquivo é lido. O hash dos originais é comparado antes e depois |
| 2. Recorde misturado com validação | Um só número servia para tempo aberto e teste de 72 h, sem olhar build nem serviços | 2.10 | `521 estabilidade`: 72 h na build A, reabertura na B, serviços desligados, sem resposta útil, registro omitido, lacunas de 89, 90 e 91 s, início às 10:17:30, com tela, CSV e relatório |
| 3. Registros não voltavam | Falta de espaço e erro de disco eram o mesmo estado, definitivo até reiniciar | 2.8 | `521 cota e falha dos registros`: cota pequena, configuração mudada na pausa, compactação e retomada sem reiniciar; depois, falha de gravação ainda ativa. Tudo conferido no ZIP |
| 4. Origem das evidências | A linha da GoPlus levava o bloco do RPC, e o texto tratava hipótese como fato | 2.1 | `521 origem das evidencias`: 100% x 0% campo a campo, Top 10 misto, várias compras de uma carteira, caso sem RPC |
| 5. Funil | A primeira regra era trocada pela que definia a classe; posições contavam como aprovadas | 2.4 | `521 classe e primeira regra`: texto, classe e regra juntos em 3.000 tokens, posição com liquidez zero, fechamento x ao vivo |
| 6. Precisão | Empate calculado com venda bloqueada; texto dizia 512 amostras por fonte | 2.5 e 2.6 | `521 origem das evidencias`: venda bloqueada com preço e liquidez válidos; endpoints com 2.000 e 100 respostas |

**Prova de que os testes detectam os erros:** cinco defeitos foram recolocados de propósito, um por vez, em cópias do código (sem limpeza de credencial, sem neutralizar fórmula, limite de 90 s trocado, serviços ignorados, registros sem retomada). Os cinco fizeram o grupo correspondente falhar.

**Exportação com o diagnóstico real:** a limpeza também rodou em uma cópia do diagnóstico enviado, com 219 MB e 446.262 linhas de CSV. Nenhuma credencial foi encontrada, nenhum texto comum foi removido, e o processo levou 39 s com o ZIP.

**Limite da limpeza:** ela reconhece nomes de campos e formatos conhecidos. Um segredo sem nome e sem formato, escrito solto em um texto, não pode ser reconhecido.

## 5. Terceira rodada: validação operacional

Os dois defeitos foram confirmados no commit `33bca2a`:

- `exitsChecked` avançava sempre que nenhum lote falhava. Uma resposta HTTP 200 vazia, ou só com outro pool, contava como monitor em dia.
- A hora da última resposta era substituída sem olhar o intervalo. Uma volta depois de 301 segundos, antes do registro seguinte, apagava a falha. Desligar e religar entre dois registros também não aparecia.

**Três medidas separadas no monitor de saídas**

| Medida | Avança quando |
|---|---|
| Serviço | O monitor termina uma passagem, mesmo sem rede |
| Transporte | Todas as consultas da passagem foram respondidas |
| Avaliação de cada posição | As regras de saída tiveram preço recente do par original e imposto conhecido |

A avaliação é guardada por carteira, contrato, pool e DEX. Vale a hora da cotação usada, então reler a mesma cotação não renova o prazo.

| Situação da posição | Conta como avaliação? |
|---|---|
| Avaliada | Sim |
| Sem cotação do par original | Não |
| Sem imposto de venda conhecido | Não |
| Liquidez suspeita, primeiras leituras zeradas | Não |
| Liquidez em investigação, leituras repetidas ou fontes divergentes | Não |
| Perda confirmada na BNB Chain | Sim, é uma conclusão: a posição é encerrada pela regra que já existia |

**Prazos, usados só na validação**

| Condição | Interrompe |
|---|---|
| Scanner sem resposta útil | Mais de 300 s |
| Posição aberta sem avaliação válida | Mais de 60 s |
| Monitor sem terminar uma passagem, com ou sem posições | Mais de 60 s |
| Programa sem registro | Mais de 90 s |
| Registro omitido, armazenamento bloqueado, scanner ou monitor desligado | Na hora |

O prazo de 60 s para o monitor sem posições é uma escolha minha para definir "enquanto estiver funcionando". Uma resposta do scanner é útil quando traz ao menos um token com preço e liquidez. A revisão independente do commit `5bc13c8` aprovou esses prazos e o critério de liquidez suspeita.

**Registro:** cada resposta é comparada com a anterior antes de substituí-la. Desligar um serviço registra a interrupção no mesmo instante. Os demais limites são conferidos uma vez por segundo, e o arquivo é salvo a cada interrupção.

**Tela, CSV e relatório** leem a mesma lista. O ZIP ganhou `estabilidade_interrupcoes.csv` e `estabilidade_posicoes.csv`. O contador de fechamentos e silêncios do programa passou a se chamar "Quedas", para não ser confundido com as interrupções da validação.

**Efeito esperado:** uma posição com liquidez suspeita sem confirmação impede a validação enquanto durar. A quarentena da próxima build é o lugar para tratar isso.

**Horário da coleta, corrigido depois do commit `5bc13c8`:** a hora da resposta útil era gravada no fim do ciclo, depois das auditorias, que duram um tempo diferente em cada ciclo. O defeito foi confirmado nos dois sentidos:

| Intervalo real entre coletas | Auditorias do ciclo anterior e do atual | Intervalo medido antes | Efeito |
|---|---|---|---|
| 301 s | 25 s e 2 s | 278 s | Escondia a interrupção |
| 299 s | 2 s e 25 s | 322 s | Criava uma interrupção indevida |

Agora vale a hora em que a cotação foi recebida, registrada antes das auditorias. O fim do ciclo é guardado à parte e só aparece como informação. Se a auditoria falhar depois da coleta, a coleta continua válida, e o ciclo falho é contado como antes.

**Testes** (`tests/Validacao521.cs`)

| Cenário | Grupo |
|---|---|
| Scanner de volta após 299, 300 e 301 s; monitor e posição após 59, 60 e 61 s; programa após 89, 90 e 91 s | `521 prazos da validacao`, com relógio simulado |
| HTTP 200 vazio, par original ausente, outro pool do mesmo contrato, duas posições com uma cotação | `521 monitor por posicao`, com o programa e o servidor simulado |
| Suspeita, investigação, fontes divergentes e perda confirmada | `521 monitor por posicao` |
| Queda e volta da conexão antes e depois do limite | `521 monitor por posicao` |
| Coletas a 299, 300 e 301 s com 25 combinações de duração das auditorias, de 0 a 240 s; auditoria lenta e auditoria fora do ar no programa | `521 coleta e fim do ciclo` |
| Desligar e religar entre registros; tela, CSV e relatório iguais | `521 monitor por posicao` |

Sete defeitos foram recolocados de propósito, um por vez, entre eles os três apontados nas revisões. Os testes acusaram os sete.

No motor entraram só duas chamadas de registro em `ManageExits`, que anotam a hora da avaliação. Nenhuma condição, ordem ou valor mudou, e as 84.076 linhas de decisão continuam idênticas às da 520.

## 6. Testes

Executados em Linux com Mono e no Windows da verificação automática, com servidor de API simulado.

| Teste | Resultado |
|---|---|
| Suíte completa no Linux, 29 grupos | 284.445 verificações, nenhuma falha |
| Suíte completa no Windows | O resultado de cada commit aparece nas verificações do [PR 8](https://github.com/ozkauan/bnb-intelligence-agent/pull/8) |
| Auto-teste do programa | Passou |
| Decisões 520 x 521, no Linux | 84.076 linhas idênticas |
| Capturas | 40 telas geradas |

**Comparação de decisões** (`tests/Decisoes.cs`): o mesmo arquivo foi compilado com o código das duas versões e recebeu as mesmas entradas, com semente fixa. São 12.000 tokens em 4 carteiras, com 75 respostas diferentes e 344 aprovações, 20.000 cálculos de compra e venda, e 400 rodadas de operação que geraram 1.954 registros. Para repetir: `Testes.exe --decisoes saida.txt` em cada versão e comparar os arquivos.

**Regressão** (`tests/Build521.cs`, `tests/Revisao521.cs` e `tests/Validacao521.cs`), além dos cenários que já existiam em `tests/Resistencia.cs`:

| Cenário pedido | Onde está |
|---|---|
| API offline, internet interrompida | `fontes fora do ar`, `521 estabilidade` |
| HTTP 200 vazio, RPC parcial, segunda fonte fora | `521 fontes` |
| Dados contraditórios, criador 100% x 0%, liquidez zero, cotação antiga | `521 dados contraditorios` |
| Top EOA e permissões desconhecidas, mesmo ticker | `521 funil`, `521 holders` |
| Configuração com mais de 5.000 caracteres, credenciais, fórmulas | `521 configuracao` |
| Reinício com posição aberta | `521 custos`, `armazenamento` |
| Reinício após perdas seguidas | `521 carteiras e shadow` |
| Mudança de versão | `521 estabilidade`, `521 carteiras e shadow` |
| Falha de gravação e encerramento inesperado | `armazenamento`, `encerramento forcado` |

Na primeira rodada, os testes novos acharam três erros na própria 521, já corrigidos: a limpeza de credenciais alterava um texto já limpo, o indicador de contrato dizia "sem alerta" com percentual de criador inválido, e o menu superior encostava na busca em 1366×768 (visto nas capturas).

## 7. Desempenho

Duas versões medidas ao mesmo tempo, na mesma máquina Linux de 4 núcleos e sem placa de vídeo. Mediana em milissegundos, tokens fictícios.

| Tokens | Atualizar 520 | 521 | Pintar 520 | 521 | Ciclo 520 | 521 |
|---|---|---|---|---|---|---|
| 50 | 5,5 | 4,9 | 43,1 | 41,5 | 43,3 | 52,5 |
| 100 | 6,7 | 7,3 | 45,3 | 42,6 | 69,5 | 74,7 |
| 250 | 14,0 | 12,6 | 44,9 | 46,9 | 139,9 | 134,9 |
| 500 | 20,0 | 19,1 | 37,2 | 35,4 | 204,2 | 207,9 |
| 1000 | 35,4 | 35,4 | 40,5 | 37,7 | 399,4 | 423,3 |

**A 521 não ficou mais rápida.** O tempo ficou próximo do anterior, com 9 ms a mais por ciclo com 50 tokens e 24 ms com 1.000, e uma medição só por tamanho, então diferenças pequenas podem ser ruído. Depois de 300 trocas de tela, a memória gerenciada cresceu 704 KB (361 KB na 520) e os recursos gráficos não aumentaram.

A memória não cresce sem parar: em uma medição separada, feita na primeira rodada, ficou em 747 KB depois de 300 trocas e em 888 KB depois de 1.500.

No Windows da verificação automática, com 500 tokens, a primeira rodada da 521 levou 13,3 ms para atualizar, 57,4 ms para pintar e 253,9 ms por ciclo. Três execuções anteriores, antes da 521, ficaram entre 9,1 e 12,8 ms, 51,9 e 92,1 ms, e 212,2 e 271,1 ms. São máquinas virtuais diferentes a cada execução, então a comparação é aproximada.

Não foi medido no Ryzen 7 5700X com RTX 3060 Ti.

## 8. Limites que continuam

- As 72 horas **não foram executadas**. Só o registro delas foi testado, com relógio simulado. As horas acumuladas em builds anteriores não valem para a 521.
- Disco cheio e erro de disco foram simulados com cota pequena e falha provocada, não com um disco real cheio.
- Nada foi testado com as APIs reais: a rede do ambiente de desenvolvimento as bloqueia.
- Leitores de tela e monitores com escalas diferentes não foram testados.
- Holders dependem de `eth_getLogs` em nós públicos, com intervalo limitado. Tokens com muito histórico podem continuar sem leitura.
- Os indicadores descrevem a informação disponível. Nenhum deles prevê resultado.
- O histórico anterior à 521 não ganha custos detalhados nem origem dos dados.

## 9. Arquivos

**Novos:** `src/70-Evidencias.cs` (origem e indicadores), `71-Funil.cs`, `72-SaudeFontes.cs`, `73-Custos.cs`, `74-Integridade.cs`, `75-Estabilidade.cs`, `76-JanelaExplicacoes.cs` (telas), `tests/Build521.cs`, `tests/Revisao521.cs`, `tests/Validacao521.cs`, `tests/Decisoes.cs`.

**Alterados:** em `src`, 01, 04, 06, 13, 15, 19, 20, 22 a 27, 30, 33, 46 a 49, 53, 55, 57, 58, 63, 64, 66 e 67. Também `tests/Interface.cs`, `tests/Resistencia.cs`, `release-version.txt`, `ROADMAP.md`, `README.md` e `UI-REDESIGN.md`.

Nos arquivos das carteiras só entraram campos novos e opcionais. As carteiras da 520 abrem na 521.

## 10. Telas

Dados fictícios de demonstração, usados só nos testes.

| | |
|---|---|
| ![Funil do ciclo](docs/interface/31-funil-1920.png) | ![Origem e conferência](docs/interface/32-origem-dados.png) |
| ![Token contraditório](docs/interface/36-contradicao.png) | ![Custos](docs/interface/33-custos.png) |
| ![Resultados](docs/interface/34-resultados.png) | ![Comparar carteiras](docs/interface/14-comparar.png) |
| ![Fontes](docs/interface/09-diagnosticos.png) | ![Estabilidade](docs/interface/35-estabilidade.png) |
| ![Agente](docs/interface/05-agente.png) | ![Oportunidades rejeitadas](docs/interface/17-rejeitadas.png) |

## 11. Onde a revisão ajuda mais

1. `src/71-Funil.cs` repete a ordem do motor para explicar os bloqueios. Um teste compara as duas em 9.000 tokens, mas uma regra nova no motor precisa entrar nos dois lugares.
2. `src/74-Integridade.cs`: formatos de credencial que ficaram de fora.
3. `src/75-Estabilidade.cs`: `QuotesCollected`, que usa a hora da última cotação útil recebida pelo scanner.
4. A lista da seção 3: quais itens entram na próxima build.
