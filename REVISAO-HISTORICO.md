# Diagnóstico contínuo e persistência (Frente A, PR 23)

Base: `main` na build 525 (`0120187`). Nada foi publicado, mesclado ou instalado. O número da build não mudou.
Todos os dados dos testes do repositório são fictícios.

## 1. O que foi implementado

| Pedido | Como ficou |
| --- | --- |
| A.1 Histórico permanente | `historico/eventos-AAAAMM.jsonl`, um arquivo por mês, com cada linha encadeada à anterior por SHA-256. Guarda operações (compra, venda parcial e final), sessões, marcadores, coortes, exportações, auditorias, importações, validação e um resumo por hora de carteira, decisões, rejeições, Shadow, erros e fontes. A leitura é um evento por vez, com filtros. |
| A.2 Marcadores de versão | Automáticos em toda mudança de build, motor, código ou parâmetros, com caixa, equity, posições abertas, motivo, justificativa, diferenças e coorte. |
| A.3 Continuidade da validação | A coorte só continua quando a compatibilidade está provada. A prova compara a identificação do código que decide e do que conta a validação, nunca o nome da versão. Na dúvida começa outra coorte, e o histórico fica. |
| A.4 Tela | Diagnósticos > Histórico: 15 indicadores, linha do tempo, 8 filtros, lista paginada e CSV. |
| A.5 Exportações | Completa, novidades, resumo, registrar auditoria, exportar desde uma auditoria e refazer uma exportação anterior. O corte da exportação e o da auditoria são separados. O corte só avança depois de o ZIP ser relido e conferido. |
| A.6 Importação | Lê ZIP ou pasta antiga, mostra uma prévia e só grava depois da confirmação. Repetir não duplica. Conflitos e registros incompletos ficam fora e aparecem no relatório. Faz cópia de segurança antes. |
| A.7 Integridade | Linha cortada, alterada, retirada ou ilegível é encontrada e avisada. Meses fechados são compactados e conferidos. Nada é apagado. |
| Relatórios automáticos | A lista é fixada no instante do corte. Um relatório feito depois não entra no ZIP. |

Regras da validação, para auditoria:
- As 72 h continuam **seguidas**, com os mesmos critérios de parada.
- Uma atualização compatível, depois de um fechamento normal, pausa a contagem por até 30 minutos. O tempo fechado não conta.
- Acima de 30 minutos, em queda, ou sem prova de compatibilidade, o trecho termina.
- Um salto do relógio do Windows acima de 30 s termina o trecho. O tempo observado vem de um contador que o relógio não altera.
- Mudar parâmetros começa outra coorte.

## 2. Defeitos encontrados e corrigidos durante os testes

1. Um registro que já estava compactado era lido sem descompactar (existia antes nesta PR). Afetava resumo e importação.
2. Depois de uma recusa do disco, a nova tentativa só acontecia quando chegava outro evento. Agora acontece sozinha.
3. Um programa que prende o arquivo por instantes, como um antivírus, já contava como falha. Agora há novas tentativas por cerca de 1 s.
4. A lista mostrava os últimos gravados, não os mais recentes por data. Um histórico importado empurraria o presente para fora da primeira página.
5. O filtro por período lia e interpretava o ano inteiro (6,6 s). Agora um dia de um ano leva 0,15 s.

## 3. Testes realmente executados

O resultado da rodada final no Windows está na descrição da PR. Uma rodada anterior teve 296.322 verificações e uma falha, no teste de tamanhos de tela: o monitor pequeno da máquina do GitHub limitava a janela. O teste passou a redimensionar de verdade e a conferir o tamanho.

- Linux, todos os grupos: 93 grupos, 294.986 verificações, 0 falhas. Depois dela só o teste do Shadow foi acrescentado, e o grupo dele passou.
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

## 6. Riscos, compatibilidade e retorno

- Risco principal: `src/75-Estabilidade.cs`, que conta a validação, mudou. A igualdade com a 525 foi testada como descrito acima.
- Os arquivos antigos são lidos como antes. Os campos novos são opcionais.
- Impacto na validação em curso: nenhum enquanto esta PR não for publicada. Se for, o código que decide é o mesmo da 525, então a contagem pode continuar após um fechamento normal de até 30 minutos.
- Voltar atrás: fechar o programa, guardar uma cópia da pasta de dados e instalar a build anterior. Ela ignora a pasta `historico/`. A continuidade da validação ao voltar não foi testada.

## 7. Pendências

- Medir no uso real o crescimento dos registros.
- Decisão de política, só do Kauan: manter 72 h seguidas ou aceitar 72 h acumuladas na mesma coorte. Aqui ficou como estava.

## 8. Arquivos

Novos: `src/18-*.cs` (cinco), `src/40-*.cs` (dois), `tests/Historico526.cs`.
Alterados: `src/01`, `33`, `54`, `67`, `74`, `75`, `95`, `99-Novidades`, `99-JanelaNovidades` e os testes correspondentes.
Plugins: nenhum foi usado. Nenhuma dependência nova.
