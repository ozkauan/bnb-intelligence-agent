# Diagnóstico contínuo e persistência (Frente A, PR 23)

Base: `main` na build 525 (`0120187`). Nada foi publicado, mesclado ou instalado. O número da build não mudou.
Todos os dados dos testes do repositório são fictícios.

## 1. O que foi implementado

| Pedido | Como ficou |
| --- | --- |
| A.1 Histórico permanente | `historico/eventos-AAAAMM.jsonl`, um arquivo por mês, com cada linha encadeada à anterior por SHA-256. Guarda operações (compra, venda parcial e final), sessões, marcadores, coortes, exportações, auditorias, importações, validação e um resumo por hora de carteira, decisões, rejeições, Shadow, erros e fontes. A leitura é um evento por vez, com filtros. |
| A.2 Marcadores de versão | Automáticos em toda mudança de build, motor, código ou parâmetros, com caixa, equity, posições abertas, motivo, justificativa, diferenças e coorte. |
| A.3 Continuidade da validação | A coorte só continua quando a compatibilidade está provada. A prova compara a identificação do código que decide e do que conta a validação, nunca o nome da versão. Na dúvida começa outra coorte, e o histórico fica. |
| A.4 Tela | Diagnósticos > Histórico: 16 indicadores, linha do tempo, 8 filtros, lista paginada e CSV. |
| A.5 Exportações | Completa, novidades, resumo, registrar auditoria, exportar desde uma auditoria e refazer uma exportação anterior. O corte da exportação e o da auditoria são separados. O corte só avança depois de o ZIP ser relido e conferido. |
| A.6 Importação | Lê ZIP ou pasta antiga, mostra uma prévia e só grava depois da confirmação. Repetir não duplica. Conflitos e registros incompletos ficam fora e aparecem no relatório. Faz cópia de segurança antes. |
| A.7 Integridade | Linha cortada, alterada, retirada ou ilegível é encontrada e avisada. Meses fechados são compactados e conferidos. Nada é apagado. |
| Relatórios automáticos | A lista é fixada no instante do corte. Um relatório feito depois não entra no ZIP. |

Regras da validação, para auditoria:
- São **dois indicadores separados**, e um nunca substitui o outro:
  - **Observação acumulada**: 72 h de observação válida somadas na mesma coorte. Sobrevive a fechamento, reinício, computador desligado e atualização compatível. Só conta tempo com os serviços funcionando.
  - **Estabilidade seguida**: 72 h consecutivas, com os mesmos critérios de parada de antes.
- Nenhum dos dois prova rentabilidade, e a soma não prova estabilidade.
- Uma atualização compatível, depois de um fechamento normal, pausa a contagem por até 30 minutos. O tempo fechado não conta.
- Acima de 30 minutos, em queda, ou sem prova de compatibilidade, o trecho termina.
- Um trecho em pausa que foi salvo é verificado de novo em cada abertura: encerramento, origem, compatibilidade, coorte, parâmetros, relógio e prazo.
- Um salto do relógio do Windows acima de 30 s termina o trecho. O tempo observado vem de um contador que o relógio não altera.
- Mudar parâmetros começa outra coorte.

## 2. Defeitos encontrados e corrigidos durante os testes

1. Um registro que já estava compactado era lido sem descompactar (existia antes nesta PR). Afetava resumo e importação.
2. Depois de uma recusa do disco, a nova tentativa só acontecia quando chegava outro evento. Agora acontece sozinha.
3. Um programa que prende o arquivo por instantes, como um antivírus, já contava como falha. Agora há novas tentativas por cerca de 1 s.
4. A lista mostrava os últimos gravados, não os mais recentes por data. Um histórico importado empurraria o presente para fora da primeira página.
5. O filtro por período lia e interpretava o ano inteiro (6,6 s). Agora um dia de um ano leva 0,15 s.

## 2b. Rodada corretiva após a revisão independente

| Item | Resultado | O que acontecia | Correção | Testes |
| --- | --- | --- | --- | --- |
| 1 Retomada de pausas | Confirmado | Um trecho salvo em pausa voltava sem nova verificação: uma queda era ignorada, e outros parâmetros deixavam o trecho preso à coorte antiga. | Verificação completa em cada abertura, comparando direto com a build de origem. Sem prova, o trecho termina com o motivo. | `526 retomada reaberta` |
| 2 Modelo híbrido | Implementado | Só existia a validação seguida. | Dois indicadores na tela, nos diagnósticos (`estabilidade_coortes.csv`) e nos relatórios, com trecho atual, melhor trecho, tempo sem observação, interrupções e motivos. | `526 dois indicadores` |
| 3 Exportações | Confirmado | O marcador do histórico avançava sem `historico.csv`. Arquivo retirado pela limpeza também movia o corte. "Mesmo tamanho" valia como "sem mudança". Arquivo cortado e refeito era contado duas vezes. | Os marcadores só avançam para o que foi escrito, relido e entregue. O conteúdo é conferido por soma. O número que faltou é pedido de novo. | `526 entrega das exportacoes` |
| 7 Resumo por hora | Confirmado | A hora inteira ia para a última configuração. | Uma parte por build, motor, parâmetros, sessão e coorte. Hora antiga misturada fica sem atribuição. | `526 horas divididas` |
| 7 Armazenamento | Parcial | O aviso só vinha no limite. | Avisos antecipados (7 dias, 1 dia, pouco disco) e indicação de cobertura incompleta. | `526 espaco e cobertura` |

**Arquivamento compactado, avaliado:** já existe. Os registros fechados são compactados no lugar, e o original só sai depois de a cópia ser relida e conferida. Uma segunda pasta de arquivo não foi criada: usaria o mesmo disco e quebraria a leitura contínua da exportação e da importação. O limite pode ir até 20 GB.

**Achados desta rodada, também corrigidos:** se o histórico não abrisse, um trecho em pausa podia continuar sem verificação; um trecho da 525 com parâmetros trocados no meio seria creditado aos últimos.

**Atualização real da 525:** o código da 525 gravou o estado, envelhecido para 40 h com dados fictícios, e a candidata abriu cópias isoladas.

| Cenário | Estabilidade seguida |
| --- | --- |
| Fechamento normal, mesma configuração | continua com 40 h |
| Reabrir a mesma build | recomeça (programa reiniciado) |
| A 525 caiu | recomeça |
| Outros parâmetros | recomeça em outra coorte |
| Em pausa, fecha e abre com outros parâmetros | termina, incompatível |
| Em pausa, cai e reabre | termina, queda antes da retomada |

O tempo válido do trecho em andamento da 525 inicia a soma da coorte só quando os registros dela provam os mesmos parâmetros desde o início do trecho.

## 2c. Segunda auditoria: identidade da reconstrução

**Confirmado.** Ao refazer uma exportação, só a quantidade de intervalos ausentes do histórico era comparada. Duas lacunas de mesmo tamanho em eventos diferentes passavam como iguais, e um conteúdo alterado também. Um segundo defeito apareceu na revisão: o LEIA-ME era escrito antes da limpeza e da conferência do histórico, então podia dizer "Conferida" enquanto a tela dizia o contrário.

**Correção**
- Cada exportação registra uma identidade SHA-256 do histórico entregue. Ela cobre o início e o limite da sequência, os eventos pedidos, os ausentes e todas as células de cada linha.
- A identidade é calculada na tabela já limpa, a mesma que é comparada byte a byte com o ZIP. Sem ela, o histórico não conta como entregue.
- Uma reconstrução só é "Conferida" com a identidade dos registros **e** a do histórico. Caso contrário aparece "Equivalência com a exportação original NÃO comprovada", com os números dos eventos diferentes.
- Um evento recuperado depois também é uma diferença, e é dito.
- A conclusão é escrita depois da limpeza e antes de fechar o ZIP. LEIA-ME e tela usam o mesmo texto.
- `Identity` continua só com os registros, para que cortes antigos ainda possam ser comparados. O histórico tem a identidade própria, e as duas são exigidas.

**Exportações antigas**, sem essa identidade: os registros são comparados, mas a equivalência aparece como não comprovada.

**Fora da conferência:** `operacoes.csv` é refeito a partir das carteiras atuais, e o LEIA-ME diz isso. Uma versão futura que mude o formato da tabela ou a limpeza dará "não comprovada" para exportações anteriores a ela, nunca uma confirmação falsa.

**Teste:** `526 refazer com identidade` (71 verificações): lacunas diferentes com a mesma quantidade, histórico indisponível, conteúdo alterado com o mesmo tamanho, recuperação total e parcial, reconstrução legítima de novidades e completa, original sem histórico e exportação antiga. Cada caso confere a tela, o LEIA-ME e a tabela dentro do ZIP.

## 2d. Achado na preparação da 526: coorte após perda do arquivo de controle

**Confirmado.** Sem `ultima-execucao-v1.json`, a versão anterior era lida dos registros, mas o código dela só era conhecido por uma tabela de builds publicadas, que nunca contém a build em execução. A coorte trocava e a observação acumulada recomeçava em zero.

**Correção.** Cada sessão grava no histórico permanente a identificação do próprio código e a raiz da coorte. A recuperação usa esse registro, só da própria sessão, gravado ao vivo e coerente com a coorte que ele nomeia. Sem ele, a coorte é nova. As outras duas leituras da tabela tinham o mesmo problema, sem mudar a contagem: sessões que caíram ficavam sem coorte no histórico, e marcadores refeitos apareciam como não provados.

Se o histórico não responder em 15 s nesse caso, a abertura dele é tentada de novo, em vez de começar outra coorte.

**Teste:** `526 controle perdido`, que não depende do número da build e confere coorte, raiz e horas somadas.

## 3. Testes realmente executados

O resultado da rodada final no Windows está na descrição da PR. Uma rodada anterior teve 296.322 verificações e uma falha, no teste de tamanhos de tela: o monitor pequeno da máquina do GitHub limitava a janela. O teste passou a redimensionar de verdade e a conferir o tamanho.

- Linux, todos os grupos: 100 grupos, 295.238 verificações, 0 falhas.
- Dois testes antigos mudaram de expectativa: a hora com troca de parâmetros agora tem uma linha por configuração, com a soma conferida, e a identificação do código foi atualizada com a prova.
- Decisões do motor comparadas com a build 525: 84.076 linhas idênticas.
- Validação com o relógio certo: 300 sequências aleatórias de batidas, falhas e quedas dão as mesmas paradas e trechos da 525. O caso artificial "sem leitura dos serviços", que o programa nunca produz, ficou fora dessa comparação.
- Dois pacotes antigos reais, em cópias isoladas e fora do repositório, importados duas vezes cada: nenhuma duplicação, histórico íntegro ao reabrir.
- Disco realmente cheio (3 MB, só no Linux) durante a importação: ela é abandonada, a pasta temporária é limpa e o histórico não muda.
- Tela conferida em imagens a 1366×768, 1920×1080 e 2560×1440 com texto a 150%.

Não testado: uso real contínuo, atualização na máquina do Kauan, queda real de energia (foi simulada cortando arquivos).

## 4. Desempenho

Medido com 40 operações por dia fictícias, na máquina Windows do GitHub e no Linux. O computador do Kauan pode dar outros tempos.

| Período | Tamanho | Abrir e conferir, Windows | Linux |
| --- | --- | --- | --- |
| 7 dias | 0,8 MB | 0,03 s | 0,16 s |
| 30 dias | 2,3 MB | 0,09 s | 0,5 s |
| 90 dias | 6,4 MB | 0,3 s | 1,7 s |
| 365 dias | 25,2 MB | 1,2 s | 6,6 s |

Com 365 dias no Windows: 23.386 eventos, 2,4 MB de memória, 0,6 s para ler todas as operações, 1,5 ms na tela para entregar 1.000 eventos.
Abrir, gravar, ler e exportar acontecem fora da tela. O motor não conhece o histórico.

## 5. Limitações

- O histórico permanente guarda operações inteiras, mas decisões, rejeições, cotações, erros e fontes só em resumo por hora. O detalhe fica nos registros da sessão, que têm limite de espaço (1 GB, ajustável até 20 GB). Estimativa: 1 GB enche em 9 a 10 dias. No limite o detalhe para de ser gravado e a lacuna é anotada; nada é apagado.
- Dados que as builds antigas não registraram ficam ausentes. Os custos detalhados de pacotes antigos não são ligados às operações importadas.
- Builds anteriores à 525 não têm identificação de código, então cada uma vira uma coorte separada.
- A prova de compatibilidade depende de testes anotados em `src/40-Compatibilidade.cs`. Quem mudar o código da validação precisa atualizar a identificação; um teste falha se isso for esquecido.

- Depois de reiniciar o computador, o contador que não segue o relógio recomeça. Nesse caso só parte das alterações de relógio durante a pausa pode ser percebida.
- Em arquivo `.gz`, a soma vem do final do próprio arquivo. Um arquivo danificado que mantenha esse final só é percebido quando for lido inteiro.
- Horas antigas com mais de uma configuração não podem ser divididas depois.

## 6. Riscos, compatibilidade e retorno

- Risco principal: `src/75-Estabilidade.cs`, que conta a validação, mudou. A igualdade com a 525 foi testada como descrito acima.
- Os arquivos antigos são lidos como antes. Os campos novos são opcionais.
- Impacto na validação em curso: nenhum enquanto esta PR não for publicada. Se for, o código que decide é o mesmo da 525, então a contagem pode continuar após um fechamento normal de até 30 minutos.
- Voltar atrás: fechar o programa, guardar uma cópia da pasta de dados e instalar a build anterior. Ela ignora a pasta `historico/`. A continuidade da validação ao voltar não foi testada.

## 7. Pendências

- Medir no uso real o crescimento dos registros.
- Decisão de política já tomada pelo Kauan: os dois indicadores, sempre separados.

## 8. Arquivos

Novos: `src/18-*.cs` (cinco), `src/40-*.cs` (dois), `tests/Historico526.cs`.
Alterados: `src/01`, `33`, `54`, `67`, `74`, `75`, `95`, `99-Novidades`, `99-JanelaNovidades` e os testes correspondentes.
Plugins: nenhum foi usado. Nenhuma dependência nova.
