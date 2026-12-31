# Integridade financeira das carteiras

30/12/2026. Rodada P1.1, frente A. Simulação apenas. Todos os testes usam dados fictícios. **Nada foi publicado, e nenhum dado do usuário foi lido ou alterado.**

## Resultado

1. **Seis falhas confirmadas na base (PR 46, `5c98c35`) e corrigidas.** As mais graves: uma venda feita com o disco recusando gravação sumia ao fechar, e uma cópia antiga da carteira era aceita como atual, o que permitia vender a mesma posição duas vezes e recomprar o token.
2. **Cada carteira passa a ter um diário financeiro.** A operação é gravada nele antes do arquivo da carteira. Na abertura, os dois são comparados, e o que falta na carteira volta.
3. **Sem prova, a carteira não compra.** As posições e as saídas continuam, os arquivos originais são guardados, e só a pessoa libera.
4. **Com a carteira íntegra, nenhuma decisão muda.** As 84.076 linhas de `--decisoes` são iguais às da build 527, com e sem os estudos.

O arquivo da carteira mantém o formato. As versões 527 e 526, compiladas, abriram e operaram carteiras gravadas aqui, e a volta para esta versão foi reconhecida.

## O que faltou do Claude Duet

Os laboratórios 43 a 47 não estão no projeto, nem o de recuperação citado no pedido. As falhas abaixo foram reproduzidas aqui, e **não se afirma que sejam as mesmas do Duet**. Para comparar, faltam: o ZIP do laboratório de recuperação, com código, sementes e vetores; o relatório dele, com a lista das falhas; e o critério usado para "recuperado".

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
| Grupos novos | 11 grupos, só com dados fictícios |
| Queda em 4 pontos de compra, parcial e venda total | Sempre a operação inteira ou nenhuma |
| 140 passos sorteados, com 18 quedas, 29 recusas e 24 cópias antigas | Nenhuma operação perdida ou repetida depois de o disco voltar |
| Disco realmente cheio e pasta somente leitura (Linux, volume de 3 MB) | A venda voltou nas duas situações, com a conta fechada |
| Volta à 527 e à 526, compiladas | Carteiras iguais nos dois sentidos |
| Decisões | 84.076 linhas iguais às da 527. Com o motor experimental ligado, só a linha da chave muda |
| Custo | Cerca de 2,5 KB por operação, menos de 0,01 ms por gravação sem operação nova, 0,3 s para ler 300 operações no Linux |

O teste antigo `armazenamento` esperava uma instalação nova depois de apagar a carteira e as cópias. O diário agora também é vestígio, então o teste confere primeiro que nada é recriado com ele ali e depois o apaga. A expectativa original continua.

## Limites e riscos

- **Pasta inteira restaurada de um backup antigo, com o histórico junto:** não há como perceber. Todos os arquivos concordam entre si.
- **Disco, pasta temporária e computador falhando juntos:** a última operação se perde, e a carteira volta ao último estado inteiro. O programa pergunta antes de fechar, exceto quando é o Windows que encerra.
- **Carteiras que já existem:** o diário começa na primeira abertura com o que o arquivo tem. Perda anterior a isso não é detectável.
- **`position_events`** é registro de diagnóstico e é escrito antes da carteira. Depois de uma queda pode ter uma linha de operação que não foi concluída. Não é usado como saldo.
- **Observações e curva de patrimônio** não estão no diário. Recriar a carteira por ele devolve o dinheiro, as posições e o histórico, e não essa pesquisa.
- A falta de energia foi simulada interrompendo a gravação em cada passo. Um corte físico não foi testado.

## Decisões que dependem do Kauan

Nenhuma nova. Publicar continua exigindo autorização para a versão.

## Arquivos

Novos: `src/240-DiarioFinanceiro.cs`, `src/241-JanelaIntegridade.cs`, `tests/Integridade11.cs`. Alterados: `src/19`, `20`, `27`, `30`, `34`, `40`, `48`, `79` e `tests/Resistencia.cs`. Os arquivos `19` (abertura e fechamento), `34` (motivo do bloqueio) e `48` (botão) não estavam na lista desta frente e mudaram em trechos pequenos.
