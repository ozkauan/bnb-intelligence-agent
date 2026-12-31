# Integridade financeira das carteiras

30/12/2026. Rodada P1.1, frente A. Simulação apenas. Todos os testes usam dados fictícios. **Nada foi publicado, e nenhum dado do usuário foi lido ou alterado.**

## Resultado

1. **Seis falhas confirmadas na base (PR 46, `5c98c35`) e corrigidas.** As mais graves: uma venda feita com o disco recusando gravação sumia ao fechar, e uma cópia antiga da carteira era aceita como atual, o que permitia vender a mesma posição duas vezes e recomprar o token.
2. **Cada carteira passa a ter um diário financeiro.** A operação é gravada nele antes do arquivo da carteira. Na abertura, os dois são comparados, e o que falta na carteira volta.
3. **Sem prova, a carteira não compra.** As posições e as saídas continuam, os arquivos originais são guardados, e só a pessoa libera.
4. **Com a carteira íntegra, nenhuma decisão muda.** As 84.076 linhas de `--decisoes` são iguais às da build 527, com e sem os estudos.
5. **O laboratório 46 do Claude Duet foi repetido em C#.** Os quatro defeitos com regressão se confirmam na 527. Três já estavam corrigidos aqui; o A1 não estava, e agora está.

O arquivo da carteira mantém o formato. As versões 527 e 526, compiladas, abriram e operaram carteiras gravadas aqui, e a volta para esta versão foi reconhecida.

## O laboratório 46 do Claude Duet, repetido em C#

O laboratório chegou depois da primeira entrega desta frente. Ele trabalhou com um modelo em Python da 527 e entregou quatro regressões em C# que nunca tinham sido compiladas. Aqui elas foram compiladas **sem mudança** e rodaram contra o aplicativo de verdade em quatro pontos do código:

| Regressão do laboratório | 527 (`09ec19d`) | PR 46 (`5c98c35`) | Integração antes (`07ed405`) | Agora |
|---|---|---|---|---|
| A1, aviso antes da gravação | falha | falha | **falha** | passa |
| A3, pico da parcial | falha | falha | passa | passa |
| A4, fechar com gravação recusada | falha | falha | passa | passa |
| A5, `.tmp` completo | falha | falha | passa, pelo diário | passa, também sem diário |

| Item | Conclusão | O que existe agora | Teste (`p1.1 integridade lab46`) |
|---|---|---|---|
| **A1** Os estudos ouviam a operação antes de ela entrar na carteira | **Confirmado e ainda aberto na integração. Corrigido** | O aviso e a linha de `position_events` saem depois da gravação. Quando duas operações são gravadas juntas, os dois avisos esperam essa gravação | `aviso` |
| **A2** A linha do log pode ficar até 2 s na memória | **Confirmado, é limite do desenho** | O log não serve de prova. A prova é o diário, que vai ao disco na hora | |
| **A3** O pico era gravado depois da venda parcial | **Confirmado, já estava corrigido** (defeito 4 abaixo) | Uma gravação só | `pico` |
| **A4** Fechar com a gravação recusada perdia a operação, e o histórico ficava com ela | **Confirmado. A perda já estava corrigida; faltavam duas partes, corrigidas agora** | Se nenhum disco aceitou a operação, ela não vai ao histórico permanente, e a sessão não é marcada como bem encerrada | `fechar` |
| **A5** O `.tmp` completo era ignorado | **Confirmado no código. Que o Windows chegue a esse estado continua sem prova.** O diário já resolvia; sem ele a venda se perdia | Sem o arquivo principal, um `.tmp` inteiro e mais novo que as cópias termina a troca. Cortado ou mais velho, não é usado | `temporario` |
| **A6** Carteira danificada voltava à cópia sem comparar com o histórico permanente | **Confirmado, já estava corrigido**, menos na primeira abertura depois de atualizar | Mesmo sem diário anterior, a comparação cobre desde a primeira operação da carteira. Se faltar alguma, as entradas esperam a decisão da pessoa | `primeira abertura` |

**Novo, achado ao repetir o A5.** Uma queda na primeira compra de uma carteira, depois do diário e antes do primeiro arquivo, parava a simulação com o pedido de recriar a carteira. Agora, com o diário inteiro, ela volta sozinha. Com o diário danificado, continua parando e nada é recriado.

**Novo, achado com o livro independente.** Uma venda parcial com custo baixado errado passava pela conta da carteira. O diário agora compara a parte do custo com a parte da quantidade. O aplicativo não produz esse erro; só um arquivo alterado produziria.

### O livro independente

| Vetores | Comparados com | Resultado |
|---|---|---|
| 12 contas de compra e venda | `PaperMath.Buy` e `Sell` | Compra igual em 1 parte em 1 bilhão, venda igual no centavo |
| 16 sequências | Carteira, conta da carteira e diário | As 6 sem defeito fecham em caixa, posições, custo, resultado, quantidade e número de operações. Das 10 com repetição ou conflito, 9 são notadas e param as entradas |
| 48 reaberturas | A contagem das 72 horas (`src/75`) | 48 iguais, na seguida e na acumulada |

- **A sequência que não é notada** é a venda de quantidade maior que a posição. O histórico guarda dinheiro, e não quantidade. O aplicativo só vende a metade ou o total da posição, então não chega a ela.
- **Repetição idêntica.** O livro do laboratório ignora; o aplicativo para e pede decisão. As duas respostas evitam contar duas vezes. Linha repetida entre o diário e a cópia de emergência é ignorada, como no laboratório.

### O que o laboratório não prova

As 3.795 execuções dele são do modelo e do protótipo em Python, e não do aplicativo. Elas indicaram onde olhar; o que vale aqui são os testes em C#. A tabela de custo em dinheiro usa um roteiro, e não operações reais.

## Defeitos

| # | Falha pedida | Conclusão | Causa | Impacto | Correção | Teste (`p1.1 integridade`) |
|---|---|---|---|---|---|---|
| 1 | Fechar durante falha de gravação | **Confirmado** | O fechamento não gravava enquanto durava a espera de 20 s, mesmo com o disco já de volta | A venda sumia, e a posição voltava aberta | Última tentativa ao fechar, diário, cópia de emergência e pergunta se nada aceitou | `fechar com falha` |
| 2 | Arquivo principal corrompido, com cópia antiga | **Confirmado** | Nada fora do arquivo dizia qual era a última operação. A abertura só avisava que "podem faltar" operações | Carteira livre para comprar com histórico incompleto, posição vendida outra vez e token recomprado | O diário reaplica o que falta. Sem diário, bloqueia | `copia antiga`, `corrupcao` |
| 3 | Arquivo antigo e válido no lugar do atual | **Confirmado** | O mesmo. Aqui nem aviso havia | O mesmo | O mesmo | `copia antiga` |
| 4 | Interrupção em compra e venda parcial | **Confirmado em parte** | A troca do arquivo já era segura. A venda parcial e o pico usado pelo trailing eram duas gravações | Após uma queda entre as duas, o trailing recomeçava do zero | Uma só gravação | `queda no meio` |
| 5 | Divergência entre saldo, posições, histórico e PnL | **Confirmado em parte** | A conferência via caixa e resultado, e não a quantidade | Quantidade multiplicada por dez passava sem aviso | Comparação com o diário na abertura e a cada gravação | `divergencias` |
| 6 | Dois danos no mesmo segundo | **Confirmado**, raro | Nome repetido para guardar o arquivo danificado | A simulação parava | Nome livre | `corrupcao` |
| 7 | Exceção no meio de uma venda | **Confirmado com falha forçada** | O caixa era creditado antes do registro dos custos, que pode falhar | Caixa sem a venda correspondente. Nunca visto em uso | Caixa, posição e histórico mudam juntos, depois do que pode falhar | `venda interrompida` |
| 8 | Operação duplicada por duas janelas abertas | **Refutado** | O programa já impede a segunda | Nenhum | Nenhuma | |
| 9 | Falta de espaço e de permissão | **Confirmado** no item 1 | A sobra do arquivo cortado ocupava o espaço da tentativa seguinte | Atrasava a volta | A sobra sai quando o arquivo principal existe | `fechar com falha` e disco real cheio |

## Como funciona

- **Diário** (`<carteira>.json.diario`, `src/240`). Uma linha por operação, com o caixa e as posições depois dela, e o resumo da linha anterior. Linha cortada no fim é descartada. Linha alterada no meio é percebida. Resumo encadeado mostra dano e troca, e **não é assinatura**: quem quiser falsificar pode refazer a cadeia.
- **Na abertura.** Iguais: segue. Carteira mais antiga: as operações voltam. Carteira mais nova: uma versão anterior esteve em uso, e as operações são conferidas e registradas. Qualquer outra diferença: bloqueia.
- **Conjunto inteiro trocado por um antigo.** O histórico permanente é comparado depois da abertura. Operação que ele tem e a carteira não tem bloqueia novas entradas.
- **Bloqueio.** Fica gravado e continua ao reabrir. A liberação exige a conta fechada, é feita em Portfólio, Histórico, botão **Integridade**, e fica registrada. As outras carteiras seguem.
- **Diário sem gravação.** Novas entradas esperam. As saídas continuam se o arquivo da carteira aceitar a gravação.
- **Evidências** (`evidencias-integridade/`). Cópia dos arquivos antes de qualquer correção, com SHA-256. No máximo 40 casos. O programa não apaga nenhum.
- **Prontidão.** Publica `conciliacao_financeira` (por hora e por carteira), `reabertura_integra` (por abertura) e `falha_gravacao_resolvida` (por falha).

## Testes

| Prova | Resultado |
|---|---|
| Grupos novos | 18 grupos, 7 deles do laboratório 46, só com dados fictícios |
| Queda em 4 pontos de compra, parcial e venda total | Sempre a operação inteira ou nenhuma |
| 140 passos sorteados, com 18 quedas, 29 recusas e 24 cópias antigas | Nenhuma operação perdida ou repetida depois de o disco voltar |
| Disco realmente cheio e pasta somente leitura (Linux, volume de 3 MB) | A venda voltou nas duas situações, com a conta fechada |
| Volta à 527 e à 526, compiladas | Carteiras iguais nos dois sentidos |
| Decisões | 84.076 linhas iguais às da 527. Com o motor experimental ligado, só a linha da chave muda |
| Custo | Cerca de 2,5 KB por operação, menos de 0,01 ms por gravação sem operação nova, 0,3 s para ler 300 operações no Linux |

Os 7 grupos do laboratório também rodaram contra a integração anterior (`07ed405`): 5 falham lá, e só `pico` e `janelas` passam.

O teste antigo `armazenamento` esperava uma instalação nova depois de apagar a carteira e as cópias. O diário agora também é vestígio, então o teste confere primeiro que nada é recriado com ele ali e depois o apaga. A expectativa original continua. Com o laboratório 46, a primeira parte mudou: um diário inteiro devolve a carteira, em vez de parar. O teste agora cobra a volta e depois apaga todos os vestígios.

## Limites e riscos

- **Pasta inteira restaurada de um backup antigo, com o histórico junto:** não há como perceber. Todos os arquivos concordam entre si.
- **Disco, pasta temporária e computador falhando juntos:** a última operação se perde, e a carteira volta ao último estado inteiro. O programa pergunta antes de fechar, exceto quando é o Windows que encerra.
- **Carteiras que já existem:** o diário começa na primeira abertura com o que o arquivo tem. Perda anterior a isso não é detectável.
- **`position_events`** é registro de diagnóstico, fica até 2 s na memória e não é usado como saldo. Uma queda pode apagar a última linha.
- **Aviso com o disco recusando.** Os estudos são avisados depois da tentativa de gravar, e não só quando ela dá certo. Se a operação se perder por inteiro no fechamento, um estudo pode ter contado uma operação que a carteira não tem. A pessoa é avisada antes de fechar.
- **Primeira abertura.** Uma falta antiga entre o histórico permanente e a carteira passa a ser vista e para as entradas dessa carteira até a pessoa decidir. As saídas continuam.
- **Janelas de 72 horas.** A observação é gravada a cada 2 minutos, então uma queda conta até 150 s a menos. Nunca conta a mais.
- **Observações e curva de patrimônio** não estão no diário. Recriar a carteira por ele devolve o dinheiro, as posições e o histórico, e não essa pesquisa.
- A falta de energia foi simulada interrompendo a gravação em cada passo. Um corte físico, o antivírus e o erro 1177 do NTFS não foram testados.

## Decisões que dependem do Kauan

Nenhuma nova. Publicar continua exigindo autorização para a versão.

## Arquivos

Novos: `src/240-DiarioFinanceiro.cs`, `src/241-JanelaIntegridade.cs`, `tests/Integridade11.cs`, `tests/Integridade46.cs`, `tests/VetoresLivro46.cs` (cópia do laboratório). Alterados: `src/18`, `19`, `20`, `27`, `30`, `34`, `40`, `48`, `79` e `tests/Resistencia.cs`. Os arquivos `18` (histórico só recebe o que está no disco), `19` (abertura e fechamento), `34` (motivo do bloqueio) e `48` (botão) não estavam na lista desta frente e mudaram em trechos pequenos.
