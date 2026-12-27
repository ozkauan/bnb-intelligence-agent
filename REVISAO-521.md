# V7.3, Build 521: auditoria e correção estrutural

Documento de entrega para revisão independente. Base: build 520 (`20729a8`). Continua somente paper trading.

**Mesclar este PR na `main` publica a build 521 para os usuários.** O PR fica aberto até o Kauan decidir.

O motor continua `V7.3`: nenhuma regra, limite, ordem de verificação ou fórmula de resultado mudou. O diagnóstico original foi lido, mas não está no repositório, que é público. Aqui aparecem só contagens e conclusões.

## 1. Pontos da auditoria do ChatGPT

"Confirmado" quer dizer que o ponto foi refeito a partir dos registros originais e do código, não apenas lido no relatório.

| Ponto | Veredito | Evidência |
|---|---|---|
| QNTS com criador em 100% e em 0% | Confirmado, causa diferente da sugerida | Não é erro de conversão de percentual, de decimais nem troca de pool. Ver 2.1 |
| Cobertura de 100% com liquidez zero e market cap desconhecido | Confirmado | A conta antiga media só parte dos campos e não olhava a qualidade |
| 23 registros esperando Top EOA que nunca viria | Confirmado | São 23 registros de 7 contratos, todos com criador em 100% e limite de 10%. A consulta já não era feita, mas a tela dizia "aguardando" |
| Funil de 65 tokens pouco explicado | Confirmado | Dos 48 "sem dados", 27 eram curvas, 13 não tinham volume, 7 tinham volume baixo; a tela juntava tudo |
| 82 eventos de RPC, 19 parciais e 8 vazios | Confirmado, mas não são falhas | Os 19 parciais são campos opcionais do contrato (`owner()`, `paused()`) que muitos tokens não têm. Os 8 vazios são buscas de eventos com zero resultados |
| Custos de GMC e 美绵绵 | Confirmado | 19 e 60 leituras refeitas, diferença máxima de 4e-15. Ver 2.5 |
| Carteira do cabeçalho confusa | Confirmado | O cabeçalho mostrava a carteira manual, e o cartão do agente, a carteira em uso |
| 31 de 35 configurações cortadas em 1.500 caracteres | Confirmado | Também havia 13 células cortadas na classificação de holders |
| 251 tentativas ignoradas pelo Shadow | Parcial | O número conta tentativas, não oportunidades. As vagas estavam todas ocupadas por estudos herdados de sessões anteriores |
| Intervalo de cerca de 60 s entre ciclos | Confirmado, causa identificada | Uma auditoria manual ocupou o programa no momento em que o ciclo começaria, e a vez era perdida |
| CPU ou memória altas | Descartado para a sessão analisada | CPU mediana de 0,82% e pico de 4,48%. Memória de 74 a 182 MB, com 219 MB durante a exportação |

## 2. Causas e correções

### 2.1 Criador em 100%

A GoPlus guarda uma leitura do nascimento do token, quando o criador ainda tem tudo, e pode devolvê-la depois de o pool já estar em negociação. Em todas as sessões analisadas, 2.235 de 3.440 auditorias vieram com 100%, em 501 contratos, quase todas com 0, 1 ou 2 holders informados. Em 11 tokens uma consulta posterior caiu de 100% para 0%. No QNTS, a GoPlus informava 1 holder enquanto o par já tinha entre 16 e 29 compras, e o RPC mostrou criador em 0%.

O inverso também vale: criador em 0% com 0 ou 1 holder veio 314 vezes e é igualmente pouco confiável.

**Correção:** cada campo crítico mostra fonte, valor recebido, valor usado, hora, validade, bloco, estado e motivo, em **Investigador › Origem e conferência**. As duas leituras aparecem lado a lado com a regra de comparação. A contradição é explicada e **o bloqueio continua**. Zero, ausente, inválido, vencido e divergente são estados diferentes.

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
| Segurança do contrato | Reprovado, contraditória, incompleta ou sem alerta. "Sem alerta" não significa seguro |
| Negociação | Possível só com pool negociável, preço e liquidez acima de zero, cotação recente e venda liberada |
| Elegibilidade | Decisão do motor, com o motivo |

### 2.4 Funil

**Agente › Funil do ciclo** tem 27 classes. Cada token fica em uma só, a da primeira regra que o parou, e a soma é igual ao total avaliado. Clicar na classe mostra os tokens, o motivo com o valor medido e os outros bloqueios.

### 2.5 Custos

| | GMC | 美绵绵 |
|---|---|---|
| Alta necessária para empatar | 6,2419% | 13,4932% |
| Melhor resultado bruto | 1,2308% | 11,8533% |
| Melhor resultado líquido | −4,7728% | −1,4579% |

As duas posições nunca chegaram a ficar positivas depois dos custos, que explicam 34,6% da perda somada. Nenhum erro foi encontrado nas fórmulas.

**Correção:** **Portfólio › Custos** separa gas, taxa da DEX, impostos, desvio e impacto, antes da simulação, durante a posição e depois de encerrada. Operações anteriores à 521 não têm esse registro e aparecem como desconhecidas, sem estimativa retroativa.

### 2.6 Fontes, HTTP 200 vazio e RPC

As falhas reais estavam em outro lugar: 228 timeouts do Honeypot.is e 79 respostas 429 da GeckoTerminal, somando todas as sessões. **Diagnósticos › Fontes** mostra, por fonte, consultas, taxa de resposta, taxa de resposta útil, média, mediana, P95, parciais, vazias, sem conteúdo, erros HTTP, uso de cache e última resposta válida. Uma resposta HTTP 200 sem o conteúdo esperado conta como "sem conteúdo", não como sucesso. Nenhuma consulta nova foi criada.

### 2.7 Carteiras

O cabeçalho dá nome à carteira exibida e, quando ela não é a do agente, mostra também o resultado do agente. Sair da ordem manual devolve a carteira anterior. **Portfólio › Resultados** separa sessão, dia, histórico, versão do motor e estratégia. Nenhum limite de risco é reiniciado por atualização.

### 2.8 Diagnóstico

- Configuração gravada inteira, com versão do formato, tamanho e hash. A leitura identifica registros cortados, ilegíveis ou alterados.
- Registros antigos cortados não podem ser recuperados pelo JSON, mas a coluna `config_key` guarda os parâmetros do motor completos.
- Antes de exportar, o programa confere JSON, colunas, fórmulas e credenciais, e grava `integridade.txt` e `integridade.json`.
- Senhas, chaves e tokens são removidos. Células que o Excel leria como fórmula são neutralizadas.

### 2.9 Shadow

Tentativas, contratos únicos sem vaga, repetições, herdados, iniciados na sessão e simuláveis aparecem separados. A tela avisa que uma alta posterior não é lucro perdido e que a amostra não representa todas as rejeições. O limite de vagas não mudou.

### 2.10 Teste de 72 horas

**Diagnósticos › Estabilidade** registra cada hora e o consolidado, que entram no ZIP. O teste só é dado como concluído com 72 h seguidas, sem intervalo maior que 90 segundos. Fechar o programa ou trocar de versão recomeça a contagem.

**Problema encontrado fora da lista:** uma sessão de 67 minutos gerou cerca de 14 MB de registros. Nesse ritmo, 72 h chegariam perto do limite de 1 GB, a partir do qual os registros param. Arquivos já fechados agora são compactados, com conferência do conteúdo antes de apagar o original, e a tela mostra a projeção de espaço.

**Ciclos:** um ciclo adiado por auditoria manual agora começa assim que ela termina. Ciclos com mais de 45 s de intervalo contam como atrasados.

## 3. Defeitos que mudariam decisões: só documentados

Não foram corrigidos porque alterariam quando o agente compra. Exigem decisão, coorte nova e testes próprios.

1. **Percentual do criador sem validação de faixa no motor.** Um valor negativo passaria pelo limite de concentração. Nenhum caso foi visto nos registros. A tela já marca como inválido e contraditório.
2. **A leitura do RPC não desfaz a contradição da GoPlus.** Um token com criador em 0% comprovado na blockchain continua bloqueado se a GoPlus disser 100%. É conservador, mas descarta tokens por dado velho.
3. **Criador em 0% com 0 ou 1 holder é aceito pelo limite de concentração.** As demais regras continuam valendo.
4. **Estudos Shadow herdados podem ocupar todas as vagas** e impedir estudos novos na sessão. Mudar isso altera a amostra.

## 4. Testes

Executados em Linux com Mono e no Windows da verificação automática, com servidor de API simulado.

| Teste | Resultado |
|---|---|
| Suíte completa no Linux, 22 grupos | 277.750 verificações, nenhuma falha |
| Suíte completa no Windows | 277.763 verificações, nenhuma falha |
| Auto-teste do programa | Passou |
| Decisões 520 x 521, no Linux | 84.076 linhas idênticas |
| Capturas | 40 telas geradas |

**Comparação de decisões** (`tests/Decisoes.cs`): o mesmo arquivo foi compilado com o código das duas versões e recebeu as mesmas entradas, com semente fixa. São 12.000 tokens em 4 carteiras, com 75 respostas diferentes e 344 aprovações, 20.000 cálculos de compra e venda, e 400 rodadas de operação que geraram 1.954 registros. Para repetir: `Testes.exe --decisoes saida.txt` em cada versão e comparar os arquivos.

**Regressão** (`tests/Build521.cs`), além dos cenários que já existiam em `tests/Resistencia.cs`:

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

Os testes novos acharam três erros na própria 521, já corrigidos: a limpeza de credenciais alterava um texto já limpo, o indicador de contrato dizia "sem alerta" com percentual de criador inválido, e o menu superior encostava na busca em 1366×768 (visto nas capturas).

## 5. Desempenho

Duas versões medidas ao mesmo tempo, na mesma máquina Linux de 4 núcleos e sem placa de vídeo. Mediana em milissegundos, tokens fictícios.

| Tokens | Atualizar 520 | 521 | Pintar 520 | 521 | Ciclo 520 | 521 |
|---|---|---|---|---|---|---|
| 50 | 3,9 | 4,7 | 33,4 | 35,6 | 34,0 | 43,1 |
| 100 | 5,8 | 6,1 | 39,3 | 39,2 | 62,0 | 68,1 |
| 250 | 10,3 | 10,3 | 40,3 | 38,1 | 123,5 | 121,2 |
| 500 | 18,7 | 22,5 | 41,9 | 42,9 | 244,3 | 254,2 |

**A 521 não ficou mais rápida.** O tempo ficou próximo do anterior, com até 9 ms a mais por ciclo com 50 tokens e uma medição só por tamanho, então diferenças pequenas podem ser ruído. Depois de 300 trocas de tela, a memória gerenciada cresceu 559 KB (402 KB na 520) e os recursos gráficos não aumentaram.

A memória não cresce sem parar: em uma medição separada, ficou em 747 KB depois de 300 trocas e em 888 KB depois de 1.500.

No Windows da verificação automática, com 500 tokens, a 521 levou 13,3 ms para atualizar, 57,4 ms para pintar e 253,9 ms por ciclo. Três execuções anteriores, antes da 521, ficaram entre 9,1 e 12,8 ms, 51,9 e 92,1 ms, e 212,2 e 271,1 ms. São máquinas virtuais diferentes a cada execução, então a comparação é aproximada.

Não foi medido no Ryzen 7 5700X com RTX 3060 Ti.

## 6. Limites que continuam

- As 72 horas **não foram executadas**. Só o registro delas foi testado, com relógio simulado.
- Nada foi testado com as APIs reais: a rede do ambiente de desenvolvimento as bloqueia.
- Leitores de tela e monitores com escalas diferentes não foram testados.
- Holders dependem de `eth_getLogs` em nós públicos, com intervalo limitado. Tokens com muito histórico podem continuar sem leitura.
- Os indicadores descrevem a informação disponível. Nenhum deles prevê resultado.
- O histórico anterior à 521 não ganha custos detalhados nem origem dos dados.

## 7. Arquivos

**Novos:** `src/70-Evidencias.cs` (origem e indicadores), `71-Funil.cs`, `72-SaudeFontes.cs`, `73-Custos.cs`, `74-Integridade.cs`, `75-Estabilidade.cs`, `76-JanelaExplicacoes.cs` (telas), `tests/Build521.cs`, `tests/Decisoes.cs`.

**Alterados:** em `src`, 01, 04, 06, 13, 15, 19, 20, 22 a 27, 30, 33, 46 a 49, 53, 55, 57, 58, 63, 64, 66 e 67. Também `tests/Interface.cs`, `tests/Resistencia.cs`, `release-version.txt`, `ROADMAP.md`, `README.md` e `UI-REDESIGN.md`.

Nos arquivos das carteiras só entraram campos novos e opcionais. As carteiras da 520 abrem na 521.

## 8. Telas

Dados fictícios de demonstração, usados só nos testes.

| | |
|---|---|
| ![Funil do ciclo](docs/interface/31-funil-1920.png) | ![Origem e conferência](docs/interface/32-origem-dados.png) |
| ![Token contraditório](docs/interface/36-contradicao.png) | ![Custos](docs/interface/33-custos.png) |
| ![Resultados](docs/interface/34-resultados.png) | ![Comparar carteiras](docs/interface/14-comparar.png) |
| ![Fontes](docs/interface/09-diagnosticos.png) | ![Estabilidade](docs/interface/35-estabilidade.png) |
| ![Agente](docs/interface/05-agente.png) | ![Oportunidades rejeitadas](docs/interface/17-rejeitadas.png) |

## 9. Onde a revisão ajuda mais

1. `src/71-Funil.cs` repete a ordem do motor para explicar os bloqueios. Um teste compara as duas em 9.000 tokens, mas uma regra nova no motor precisa entrar nos dois lugares.
2. `src/74-Integridade.cs`: formatos de credencial que ficaram de fora.
3. `src/75-Estabilidade.cs`: o critério de 90 segundos sem registro como interrupção.
4. A lista da seção 3: quais itens devem entrar, e em que versão.
