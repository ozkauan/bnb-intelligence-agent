# Rodada de infraestrutura: atualizador e base de aprendizado

29/12/2026. Itens D1, D2 e D3 do [roadmap](ROADMAP.md#depois-da-527), sobre a `main` da build 527 (`09ec19d`). Paper Mode. **Nada foi mesclado, publicado ou instalado, e nenhum número de build foi dado.** Aguarda a nova revisão independente e a autorização do Kauan.

## 1. Resumo

| Item | Situação | Resultado |
|---|---|---|
| D3, capacidade do atualizador | Implementado e testado no Windows | De 2.097.152 para **16.777.216 bytes** de código |
| Quem tem o atualizador antigo | Testado com o arquivo distribuído, byte a byte | Recebe uma versão de transição e troca o atualizador com um clique. Quem pular versões chega ao mesmo caminho |
| D1, cortes coincidentes | Reproduzido na 527 e corrigido | Toda divisão congelada pelo programa volta a abrir |
| D2, manifesto da exportação | Reproduzido na 527 e corrigido | Na dúvida, recusa antes de alterar qualquer arquivo |
| Decisões do motor | Comparadas com a 527 | Idênticas: 84.076 linhas, com e sem os estudos |

**Build 528.** Preparada em 31/12/2026, sem merge nem publicação. O número, a última correção e o tamanho atual estão na [seção 19](#19-preparação-da-build-528).

**Revisão corretiva.** A revisão independente deixou três apontamentos. Os três foram confirmados e corrigidos: [seção 18](#18-revisão-corretiva).

**O que a próxima publicação precisa respeitar:** a primeira versão com esta mudança tem de caber em 2 MiB. Esta tem 2.060.131 bytes, e sobram 37.021. Só depois dela o código pode crescer.

**Limite principal:** o atualizador antigo não sabe trocar a si mesmo. A troca é feita pelo programa, com confirmação. Ver a [seção 6](#6-transição-e-recuperação).

## 2. Arquitetura anterior e nova

**Caminho auditado.** `BNB-Intelligence.exe` chama `iniciar.cmd`, que chama `Atualizador.ps1`. Ele lê `update.json` na branch `updates`, confere a assinatura e o hash, compila `Agent.cs` com o `csc.exe` do Windows, roda o autoteste, troca os arquivos e abre `BNB-Intelligence-App.exe`. O código do `BNB-Intelligence.exe` não está no repositório, então ele não foi auditado nem alterado.

**Limites encontrados no caminho antigo**

| Onde | Limite | Efeito |
|---|---|---|
| `Atualizador.ps1` instalado | Código de 2.097.152 bytes | É o gargalo. Não muda sem trocar o arquivo |
| `Atualizador.ps1` instalado | Resposta de 4.194.304 bytes | Em Base64, caberiam cerca de 3 MB de código |
| `publicar.yml` e `verificar.yml` | 2.097.152 bytes | Repetem o limite do cliente |
| Leitura de JSON no PowerShell 5.1 | Sem barreira até 2,8 milhões de caracteres | Testado com o pacote máximo |
| Autoteste | 20 s | 2,4 s nesta medição. Um computador muito lento poderia recusar uma versão boa |
| Rede | 9 s por leitura, sem prazo total | Um servidor lento prenderia a abertura |
| A cada abertura | Baixa o pacote inteiro (2,7 MB) e compila tudo de novo | Cresceria junto com o código |
| Troca dos arquivos | Sem registro | Uma queda no meio faz a versão anterior guardada ser perdida. **Confirmado** em teste |
| `csc.exe` | Nenhum até 16 MiB | 388 MB de memória e 21 s com 16 MiB |

**Como fica**

| | Formato 1 | Formato 2 |
|---|---|---|
| Quem lê | Atualizador antigo | Atualizador 2 |
| Arquivos no canal | `update.json` | `v2/manifesto.json` e `v2/codigo-N.gz` |
| Código | Base64 dentro do JSON | Compactado, em arquivo próprio |
| Sem versão nova | Baixa tudo | Baixa cerca de 1 KB |

A mesma chave assina os dois. Enquanto o código couber em 2 MiB, os dois formatos levam a mesma versão.

## 3. Por que esta solução

| Alternativa | Conclusão |
|---|---|
| Só aumentar o número | **Não funciona.** Quem já instalou continua com o limite antigo, e o JSON com Base64 bate nos 4 MiB logo depois |
| Reduzir o texto do código | Sem comentários de linha inteira e sem recuo, o código da 527 cai de 2,02 para 1,81 MB. Dá cerca de uma rodada, e piora a leitura do que foi assinado |
| Pacote antigo com o código compactado dentro, que se expande no computador | Funcionaria sem trocar o atualizador. Recusada: um programa que descompacta e compila outro se parece com malware para antivírus, e tudo teria de caber nos 20 s do autoteste |
| Enviar o programa já compilado | Recusada. O computador deixaria de compilar o código que foi publicado e revisado |
| Vários arquivos de código | Possível no futuro, no formato 2. Hoje só acrescentaria casos de falha |
| **Atualizador novo, com o canal antigo preservado** | **Escolhida.** Tem limite maior de verdade, não quebra ninguém e não muda como o código chega: assinado, aberto e compilado no computador |

**Por que 16 MiB.** O código cresceu cerca de 0,4 MB por rodada grande: 1,21 MB na 524, 1,60 na 526 e 2,02 na 527. Nesse ritmo, 16 MiB dão mais de 30 rodadas. O tamanho máximo compila em 21 s na máquina de teste, com folga para os 180 s do prazo. O pacote compactado tem teto próprio de 6.291.456 bytes. O código atual comprime 3,1 vezes, e 16 MiB nessa razão ocupam 5,2 MB.

## 4. Compatibilidade com instalações antigas

| Situação | O que acontece | Testado |
|---|---|---|
| Atualizador antigo, versão de até 2 MiB | Atualiza como sempre | Sim, com 2.097.152 bytes exatos |
| Atualizador antigo, código acima de 2 MiB no canal | Recebe a versão de transição, que fica parada em `update.json` | Sim |
| Ficou meses sem abrir e pulou versões | O mesmo caminho: transição, troca do atualizador, versão atual | Sim, da 521 fictícia, com três publicações no meio |
| Não quer trocar o atualizador | Continua na versão de transição, com um aviso a cada abertura. Nada para de funcionar | Sim |
| Atualizador 2, canal ainda só no formato 1 | Lê o formato antigo | Sim |
| `Atualizador.ps1` modificado por alguém | O programa não mexe nele e indica o ZIP | Sim |

**Trava na publicação.** `empacotar.ps1` recusa código acima de 2 MiB se a versão em `update.json` não trouxer o atualizador novo. O pull request faz a mesma conferência. Assim, não é possível deixar o canal antigo parado em uma versão sem saída.

## 5. Capacidade, em bytes

| | Antes | Depois |
|---|---|---|
| Código | 2.097.152 | **16.777.216** |
| Pacote baixado | 4.194.304 | 6.291.456, compactado |
| Tamanho deste código | 2.022.905 na 527 | 2.060.131 |
| Livre na versão de transição | 74.247 | **37.021** |
| Livre depois da transição | | 14.717.085 |

## 6. Transição e recuperação

**A troca automática não é segura sem o usuário.** O atualizador antigo só instala o programa. O programa poderia trocar o arquivo sozinho, mas isso mudaria, sem aviso, o que abre o aplicativo. Por isso a troca pede confirmação:

1. A versão de transição chega pelo atualizador antigo, que confere a mesma assinatura. O atualizador novo vem dentro dela.
2. O programa avisa uma vez por abertura. Não abre janela nem interrompe o monitor.
3. Em **Configurações › Interface › Atualizador**, o usuário confirma.
4. O programa só continua se o arquivo atual for exatamente um dos distribuídos, pelo SHA-256.
5. O arquivo novo roda antes no próprio computador, em modo de conferência, sem alterar nada.
6. O antigo é guardado, a troca é um passo único do sistema de arquivos, e o resultado é conferido.
7. `Restaurar-atualizador.cmd` desfaz.

Quem preferir pode extrair o [ZIP](downloads/BNB-AutoUpdater-Windows.zip) por cima e executar `Instalar.cmd`.

**Na atualização do programa,** o atualizador 2 prepara e confere tudo em `.atualizador\troca` antes de tocar na versão em uso. Com o registro gravado, uma queda é concluída ou desfeita na próxima abertura, sem internet.

**Segurança**

| Verificação | Situação |
|---|---|
| Assinatura RSA, SHA-256, produto, Paper Mode e formato | Mantidos. O pacote compactado ganhou hash próprio |
| Versão antiga não autorizada | Mantido. Sem `maior-versao.txt`, vale o número do código local, e antes valia 500. Registro ilegível bloqueia a atualização |
| Versão anterior guardada | Novo: uma atualização que falha não muda a versão guardada ([seção 18.1](#181-a-versão-guardada-quando-a-atualização-falha)) |
| Tamanho | Exato e assinado, antes e depois de descompactar. A escrita para no byte assinado |
| Download | Arquivo temporário, prazo total de 180 s, sem redirecionamento |
| Compilação e autoteste antes da troca | Mantidos. A compilação ganhou prazo de 180 s, e o autoteste passou de 20 para 60 s no computador. Nos workflows continua em 20 s |
| Espaço em disco | Novo: conferido antes de baixar |
| Chave de publicação | Nunca usada em teste. Fica só no passo de assinatura e sai do ambiente antes do envio pelo git |

## 7. Correções D1 e D2

Feitas no [PR 36](https://github.com/ozkauan/bnb-intelligence-agent/pull/36), só em `src/134-AprendizadoDados.cs`. Detalhes e tabela de situações em [REVISAO-APRENDIZADO](REVISAO-APRENDIZADO.md#integridade-da-exportação-depois-da-527).

- **D1, confirmado.** Os cortes eram as horas das amostras em 60% e 80%, sem conferir se eram diferentes. Agora um corte é sempre a hora de uma amostra real, com mais de 125 minutos entre as partes. Se 60% e 80% já serviam, nada muda. Se nenhum par serve, não há divisão, e o relatório diz que faltam horários diferentes.
- **D2, confirmado.** O manifesto era procurado por um trecho exato de texto. Agora é lido campo a campo, e campo ausente, repetido, de outro tipo ou contraditório invalida o arquivo.
- **Achado no Windows, na primeira integração.** Um manifesto cortado no meio de uma hora parava a exportação com um erro técnico, sem a explicação certa e sem mudar arquivos. O leitor de JSON do .NET falha onde o do Linux aceita. Corrigido, e o teste agora corta `manifesto.json` e `cortes.json` em todas as posições.
- **Achado na revisão, confirmado.** Uma tabela aberta em outro programa parava a exportação depois de outra já ter mudado. Agora todas são abertas antes.

## 8. Testes que reproduziam cada problema

Repeti os testes de D1 e D2 sobre o código da 527, nesta integração:

| Teste | Na 527 |
|---|---|
| `aprendizado cortes coincidentes` | Falha: os dois cortes às 22:00 |
| `aprendizado cortes reabertos` | Falha: a pasta congelada nasce com cortes iguais |
| `aprendizado manifesto` | Falha: sem `cortes.json` e com espaços no manifesto, a exportação seguiu |
| `aprendizado manifesto ausente` | Falha: a pasta de um estudo foi tratada como nova |
| `aprendizado exportacao interrompida` | Falha: tabela em uso com outra já alterada |
| `aprendizado cortes validos` | Passa, como esperado: os cortes que já serviam não mudaram |

No atualizador, com o arquivo distribuído:

| Teste | No antigo |
|---|---|
| `antigo recusa 2.097.153 bytes` | Recusa. É o limite do D3 |
| `defeito conhecido do antigo` | Depois de uma queda no meio da troca, a versão anterior guardada é perdida |

O teste de escrita que falha também achou um defeito no atualizador novo, já corrigido: se a falha viesse depois de gravar o número da versão, a versão antiga voltava e a nova nunca mais era oferecida.

## 9. Resultado depois das correções

**Atualizador, no Windows, com PowerShell 5.1 e `csc.exe` de verdade.** Pacotes fictícios, chave criada na hora e um servidor HTTPS local no lugar do GitHub. O atualizador antigo é o arquivo distribuído, sem alteração.

| Grupo | Cobre | Verificações |
|---|---|---|
| Antigo | Pacote compatível, limite exato, um byte acima, canal parado, ZIP por cima | 53 |
| Novo | Acima de 2 MiB, 16 MiB exatos e um byte acima, assinatura, hash, manifesto inconsistente, download interrompido ou incompleto, servidor parado, compilação e autoteste que falham, versão antiga, restauração | 344 |
| Queda | Processo derrubado em cada uma das 16 escritas da troca, no meio de 10 delas, e na restauração. Depois, escrita que falha em cada ponto | 1.089 |
| Disco | Volume real de 300 MB, com espaço faltando antes e no meio | 49 |
| Canal | Empacotar e publicar em um repositório git local | 36 |
| Código real | 526 e 527 publicadas até uma versão de 4 MB, com a janela aberta | 97 |
| Medidas | Tempo e memória, seção 12 | 8 |

Em todos os pontos de queda, a pasta voltou a abrir sem internet, com código e programa da mesma versão, e chegou à versão nova depois.

**Suíte completa no Windows, no commit `3d33e9b`:** 338.511 verificações, **nenhum grupo com falha**. A 527 tinha 337.291. Nenhum teste foi removido, pulado ou enfraquecido.

A primeira integração (`0dc1dcd`) teve um grupo com falha, `aprendizado manifesto`: era o defeito do manifesto cortado, descrito na seção 7. A correção veio do PR 36, e a suíte inteira rodou de novo.

## 10. Decisões contra a 527

O teste `--decisoes` passa 12.000 tokens fictícios por quatro carteiras, com 339 aprovações e 1.954 operações, e grava cada resposta. No Windows, na mesma execução da suíte:

| Comparação | Resultado |
|---|---|
| Integração com os estudos desligados e ligados | 84.076 linhas idênticas |
| Integração e `main` (527), compiladas na mesma máquina | **Decisões idênticas** |

O mesmo resultado saiu no Linux, com o mesmo SHA-256 nos três arquivos, antes da última correção de D2. Ela só muda a leitura da pasta exportada, e o Windows repetiu a comparação depois dela.

O hash do código de decisão continua `10463bed6ef8e08c`, e o da contagem, `18823eeb06489e39`. Só o dos estudos mudou, para `8c24708cb11ba975`, por causa de `src/134`. A coorte é a mesma. Motor V7.4, entrada de US$ 5, stops, alvos, estratégias, `StrictBlocks` e consultas experimentais não foram tocados.

## 11. Migração e preservação dos dados

Dados fictícios gravados pelo código publicado da 526 e da 527: uma posição aberta, uma venda parcial, limite de armazenamento de 5 GB e 40 horas de trecho seguido. No Windows, cada pasta passou por: atualizador antigo, versão de transição, troca do atualizador com o programa aberto, versão de 4 MB, `Restaurar-versao.cmd` e volta do atualizador antigo.

| Dado | Resultado |
|---|---|
| Saldo, posição e operações | Iguais em todos os passos |
| Coorte e motor | Iguais |
| Observação acumulada | Continua, com as 40 horas |
| Estabilidade seguida | Continua com 40 horas na passagem para a versão nova. Reabrir a **mesma** build ainda recomeça o trecho, como já era |
| Histórico permanente | O que existia continua no começo dos arquivos, byte a byte |
| Limite de 5 GB | Mantido |

Trocar o atualizador não fecha o programa, então não interrompe a contagem.

## 12. Memória e desempenho

Máquina do GitHub. O código maior é o atual repetido, e compila de verdade.

| Atualizador | Código | Baixado | Instalar | Compilar | Autoteste | Memória do atualizador | Memória do compilador | Abrir sem novidade |
|---|---|---|---|---|---|---|---|---|
| Antigo | 2,06 MB | 2,74 MB | 6,3 s | 3,0 s | 2,4 s | 131 MB | 85 MB | 2,3 s |
| Novo | 2,06 MB | 0,65 MB | 3,7 s | 1,6 s | 1,3 s | 131 MB | 84 MB | 0,6 s |
| Novo | 4,11 MB | 1,31 MB | 5,7 s | 3,4 s | 1,4 s | 137 MB | 132 MB | 0,7 s |
| Novo | 8,22 MB | 2,61 MB | 10,0 s | 7,6 s | 1,3 s | 140 MB | 214 MB | 0,7 s |
| Novo | 16,45 MB | 5,23 MB | 23,6 s | 20,9 s | 1,3 s | 142 MB | 388 MB | 0,7 s |

Com a rede limitada a 5 Mbit/s, a instalação completa leva 8,1 s no antigo e 5,2 s no novo. O autoteste não cresce nesta medição, porque o código repetido não traz testes novos.

**Consumo do programa,** em 1.440 ciclos simulados: a tela leva 1,17 ms em média com os estudos desligados, 1,13 ms como entregue e 1,30 ms com tudo ligado. A CPU fica entre 1,9 e 2,1 s, e a memória cresce até 1 MB. Consultas à rede: 0, 0 e 28.

## 13. Limites e riscos

1. **Nada rodou no computador do Kauan.** O Windows testado é o Server 2025 do GitHub.
2. O `BNB-Intelligence.exe` não foi testado. Os testes começam no `iniciar.cmd`, que ele chama.
3. Um antivírus pode estranhar o programa gravar um arquivo `.ps1` e chamar o PowerShell. Se bloquear, o atualizador antigo continua valendo, e o ZIP resolve.
4. A trava da transição procura uma marca no código. Ela prova que o atualizador novo está lá, e não que cada pessoa trocou.
5. Quem nunca trocar deixa de receber versões quando o código passar de 2 MiB. Uma correção urgente para essas pessoas teria de caber em 2 MiB.
6. A assinatura prova a origem. Quem controla a conta do GitHub e o secret continua podendo publicar.
7. Um disco com defeito, que grave errado e leia certo, não é coberto.
8. Limites de D1 e D2 em [REVISAO-APRENDIZADO](REVISAO-APRENDIZADO.md#integridade-da-exportação-depois-da-527). Uma pasta que a 527 já congelou com cortes iguais continua recusada.

## 14. Arquivos e pull requests

| PR | Conteúdo | Arquivos principais |
|---|---|---|
| [35](https://github.com/ozkauan/bnb-intelligence-agent/pull/35) | D3 | `atualizador/`, `src/140` a `142`, `src/40`, `src/67`, os três workflows, o ZIP, `tests/Atualizador.cs` e `tests/atualizador/` |
| [36](https://github.com/ozkauan/bnb-intelligence-agent/pull/36) | D1 e D2 | `src/134`, `src/40`, `tests/IntegridadeExportacao.cs` |
| [37](https://github.com/ozkauan/bnb-intelligence-agent/pull/37) | Integração, este relatório e a memória | Os dois acima e `docs/memoria/` |

## 15. Como publicar, quando houver autorização

1. Revisão independente do PR 37.
2. Dar o próximo número em `src/19-JanelaEstado.cs` e `release-version.txt`, e repetir a suíte. **Sem código novo além disso**, para manter a folga.
3. Um único merge do PR 37. Encerrar o 35 e o 36 sem merge.
4. Conferir no canal: `update.json` e `v2/manifesto.json` com o mesmo número, assinaturas válidas e o código igual à `main`.
5. Atualizar o computador do Kauan, conferir saldo e horas, e só então trocar o atualizador.
6. Deixar código acima de 2 MiB para a publicação **seguinte**.

**Se der errado:** `Restaurar-versao.cmd` volta o programa, e `Restaurar-atualizador.cmd` volta o atualizador. No canal, uma correção sai com número maior. Nunca apague `update.json`.

Mesclar sem mudar o número não publica: o workflow roda e recusa.

## 16. Verificações

| O que | Resultado |
|---|---|
| [Suíte completa e decisões, integração](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52580958203/job/162697435991) | Passou em `3d33e9b` |
| [Atualizador, nove grupos, integração](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52580958055) | Passou em `3d33e9b` |
| [Suíte completa do PR 35](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52572869625/job/162669271498) | Passou em `1f78dd1`, com 337.337 verificações |
| [Atualizador do PR 35](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52572869747) | Passou em `1f78dd1` |
| [Suíte completa do PR 36](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52580666490/job/162696481288) | Passou em `54188fd`, com 338.461 verificações |

**Commit final do código: [`3d33e9b`](https://github.com/ozkauan/bnb-intelligence-agent/commit/3d33e9b81b27512e676b3751accaeb7cc5d448d0).** O commit seguinte no PR 37 só completa este relatório e a memória. As verificações dele aparecem em [checks](https://github.com/ozkauan/bnb-intelligence-agent/pull/37/checks).

## 17. O que depende do Kauan

| Ponto | Recomendação |
|---|---|
| Revisão independente e publicação | Publicar esta rodada antes de qualquer frente grande de código |
| Troca do atualizador com um clique ou automática | **Um clique**, como está. Automática seria possível com as mesmas conferências, mas mudaria sem aviso o arquivo que abre o programa. Só com autorização expressa |

## 18. Revisão corretiva

29/12/2026. A revisão independente do commit `60f1e3c` aceitou a arquitetura do atualizador, a correção D1 e as principais correções de D2, e deixou três apontamentos. **Os três foram reproduzidos antes de qualquer correção.** Esta seção substitui os números das seções 5, 9, 12, 14 e 16 onde eles diferem.

| Apontamento | Conclusão | Situação |
|---|---|---|
| 1. A versão guardada se perde quando a atualização falha | **Confirmado** | Corrigido no PR 35 |
| 2. A exportação incremental aceita um tamanho menor no manifesto | **Confirmado** | Corrigido no PR 36 |
| 3. O manifesto contradiz o relatório de prontidão | **Confirmado** | Corrigido no PR 36 |

### 18.1. A versão guardada quando a atualização falha

**Causa.** A troca grava, nesta ordem, o código, o programa, a versão anterior e o número da versão. Se a gravação do número falhava, a volta devolvia o código, o programa e o número, mas não a versão anterior. No lugar da 600 ficava a 601, igual à que estava em uso.

**Impacto.** A versão em uso continuava funcionando. Mas `Restaurar-versao.cmd` voltava para ela mesma, e a última opção de recuperação estava perdida. O defeito só existia no atualizador novo, que nunca foi publicado.

**Correção.** Antes de tocar em qualquer arquivo, a troca copia também a versão guardada para `.atualizador\troca\guardado.cs`, confere a cópia e registra o hash em `pronto.json`. A volta devolve essa cópia. Se antes não havia versão guardada, a volta também não deixa uma falsa. A conferência de espaço livre passou de seis para sete vezes o tamanho do código.

**Testes novos,** no Windows, com pacotes fictícios:

| Teste | Antes, em `544bfe3` | Depois |
|---|---|---|
| Escrita que falha em cada ponto da troca | **Falhou** nos 3 pontos depois de `anterior.cs` trocado | Passou nos 17 |
| O cenário 600, 601 e 602, com falha em `maior-versao.txt` | **Falhou**: a 600 se perdeu | Passou |
| Primeira atualização que falha, sem versão guardada | **Falhou**: guardou a versão em uso como anterior | Passou |
| Falha ao encerrar a troca | **Falhou** | Passou |
| Queda com a 600 já trocada e a preparação danificada | **Falhou** | Passou |
| Queda em cada escrita da própria volta | Não se aplica: a volta não devolvia a versão guardada | Passou nas 6 |
| Escrita que falha e continua falhando | Passou | Passou nos 17 |
| Processo derrubado em cada escrita, e no meio dela | Passou | Passou nos 17 e nos 11 |

Logo depois de cada falha, e antes de abrir de novo, o teste confere: código e programa da 601 iguais byte a byte, número 601, a 600 guardada igual byte a byte e nenhuma sobra. Depois, em uma cópia da pasta e sem rede, `Restaurar-versao.cmd` precisa voltar à 600.

**Limites.** Se uma queda deixar a troca pronta, a abertura seguinte conclui a 602, e a versão guardada passa a ser a 601. É o resultado normal de uma atualização concluída. Se o disco estragar a própria cópia em `troca` e a troca não puder ser concluída, a 600 não volta, e o registro avisa.

### 18.2. Tamanho menor no manifesto

**Causa.** A conferência só recusava uma tabela **menor** que o tamanho registrado. Com um tamanho menor que o verdadeiro, a tabela era cortada ali, e a leitura seguia da sequência antiga. As linhas do meio não voltavam, e a exportação dizia que o conteúdo anterior continuava valendo.

**Impacto,** em `amostras.csv`, com 42 linhas esperadas:

| Tamanho no manifesto | Linhas inteiras, antes | Depois |
|---|---|---|
| Zero | 2 | 42 |
| Um byte | 0 | 42 |
| Metade | 20 | 42 |
| No meio de uma linha | 40, e uma emendada em outra | 42 |
| No fim exato de uma linha | 41 | 42 |

**Correção.** O manifesto passa a guardar um hash da sequência, do primeiro e do último registro, e do tamanho e dos bytes confirmados de cada tabela. Ele é conferido antes de qualquer corte. Se não confere, as tabelas são refeitas dos registros do programa, e a mensagem avisa.

| Caso que precisava continuar | Resultado |
|---|---|
| Bytes a mais, de uma exportação interrompida | Não entram no hash. São descartados, e só o que é novo é escrito, sem refazer |
| Pasta criada pela 527 | Refeita uma vez, com os mesmos cortes. Depois volta a acrescentar, e a 527 ainda abre a pasta |
| Memória, com 20 mil amostras e 48 MB | Pico de 92 a 97 MB, antes e depois |
| Tempo ao acrescentar, no Linux | 62 a 68 s antes, 65 a 66 s depois. Refazer uma pasta da 527: 96 s, uma vez |

**Achado na conferência desta correção, confirmado.** Refazer apagaria linhas que só a pasta tem, se faltasse um dia nos registros do programa. Agora, se falta algum registro e a tabela já tem linhas, a exportação recusa antes de escrever e orienta a usar outra pasta.

### 18.3. Manifesto contra o relatório de prontidão

**Causa.** O relatório só era lido quando o manifesto não servia. Sem `cortes.json`, um manifesto com `CortesCongelados` em falso bastava para o estudo virar provisório. O manifesto legítimo de antes do congelamento causava o mesmo.

**Correção.** Os dois precisam concordar. A tabela vale para uma pasta **sem** `cortes.json`:

| Manifesto | Relatório | Resultado |
|---|---|---|
| Não congelado, ou de antes do congelamento | Congelado | Recusa: os dois se contradizem |
| Não congelado | Ausente ou cortado | Recusa: não há como saber |
| Congelado | Qualquer um | Recusa: `cortes.json` sumiu |
| Não congelado | Não congelado | Continua |
| O que abre uma pasta nova | Ainda não existe | Continua: é a primeira exportação interrompida |

Com `cortes.json` íntegro, o estudo continua, e o manifesto errado ou antigo é refeito. Em toda recusa, o teste confere que nenhum arquivo mudou.

**Testes de 18.2 e 18.3:** `aprendizado tabelas`, `aprendizado relatorio e manifesto` e `aprendizado registros incompletos`. Repeti os três sobre o código de `60f1e3c`, e os três falham. No código novo, passam.

**Limites**
1. O hash acha erro, troca e corte. Ele não impede quem altere a tabela e refaça o hash.
2. Se `cortes.json` sumir e o manifesto e o relatório forem trocados **juntos** pelos antigos, os dois concordam, e a pasta parece provisória.
3. Sem manifesto legível, a perda só do fim dos registros não é percebida.
4. Quem apagar o relatório de uma pasta sem estudo precisará exportar para outra pasta.

### 18.4. Validação final

No Windows do GitHub, no commit `10f391a`, com dados fictícios, chave de teste e servidor local:

| O que foi pedido | Resultado |
|---|---|
| Testes direcionados, antes e depois | Falham no código revisado e passam no novo, nos três apontamentos |
| Nove grupos do atualizador | **2.869 verificações, nenhuma falha.** Eram 1.676 |
| Suíte completa | **339.113 verificações, nenhum grupo com falha.** Eram 338.511 |
| Decisões contra a 527 | **Idênticas:** 84.076 linhas, com e sem os estudos, e contra a `main` compilada na mesma máquina |
| Migração da 526 e da 527 | Saldo, posição, 2 operações, coorte, observação acumulada, 40 horas seguidas e histórico preservados |
| Limite personalizado de 5 GB | Preservado em todos os passos |
| Recuperação sem internet | Passou depois de cada falha, queda e volta interrompida, com zero acessos à rede em `Restaurar-versao.cmd` |
| Tempo e memória do atualizador | Sem mudança relevante: 3,7 s e 133 MB na versão de transição, 23,6 s e 146 MB em 16 MiB |

### 18.5. Tamanho da versão de transição

| | `60f1e3c` | Agora |
|---|---|---|
| Código | 2.056.554 bytes | **2.060.131 bytes** |
| Livre no limite antigo de 2.097.152 | 40.598 | **37.021** |

Item 1: 769 bytes. Itens 2 e 3: 2.808 bytes. As correções couberam, então não foi preciso propor alternativas.

### 18.6. O que mudou desde `60f1e3c`

| Arquivo | Mudança |
|---|---|
| `atualizador/Atualizador.ps1`, `src/140` e o ZIP | Item 1. Os três têm o mesmo atualizador |
| `src/134` | Itens 2 e 3 |
| `src/40` | Hash dos estudos: `8c24708cb11ba975`. Decisão, contagem e coorte iguais às da 527 |
| `tests/atualizador/` | Conferência logo depois de cada falha e seis casos novos |
| `tests/IntegridadeExportacao.cs` | Três grupos novos |
| Relatórios e memória | Esta seção, `REVISAO-APRENDIZADO.md`, `BUG_HISTORY` e `PROJECT_STATE` |

Nenhum teste existente foi removido ou enfraquecido. [Comparação completa](https://github.com/ozkauan/bnb-intelligence-agent/compare/60f1e3c...claude/integracao-infraestrutura). 

**Commit final do código: [`10f391a`](https://github.com/ozkauan/bnb-intelligence-agent/commit/10f391a0cdc4b99cbffb13c66145dbf20629e773).** O commit seguinte só completa este relatório e a memória.

| Verificação | Commit | Resultado |
|---|---|---|
| [Suíte completa e decisões, integração](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52605225705/job/162781098840) | `10f391a` | Passou |
| [Nove grupos do atualizador, integração](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52605225560) | `10f391a` | Passou |
| [Item 1 reproduzido, antes da correção](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52594881242/job/162745547392) | `544bfe3` | Falhou, como esperado |
| [PR 35](https://github.com/ozkauan/bnb-intelligence-agent/pull/35/checks) | `bf006f6` | Passou |
| [PR 36](https://github.com/ozkauan/bnb-intelligence-agent/pull/36/checks) | `f33751e` | Passou |
| [PR 37, commit de documentos](https://github.com/ozkauan/bnb-intelligence-agent/pull/37/checks) | O último | Ver a página |

A troca do atualizador continua com um clique e confirmação. Nada foi mesclado, publicado ou instalado.

## 19. Preparação da build 528

31/12/2026. O Claude fez a revisão no lugar do ChatGPT, a pedido do Kauan, e aprovou tecnicamente o PR 37 em `aae37fc`, com um defeito que não impedia a publicação. O Kauan pediu a correção. Este commit parte de `aae37fc`, e o PR 37 continua como estava. **Merge, publicação e instalação ainda dependem do Kauan.**

**O defeito. Confirmado,** e já existia na 527. Se o programa perdesse todos os registros da base de aprendizado, a base nova recomeçava do número 1, sem nenhum salto. Ao exportar para a pasta antiga, o programa via "outros registros", avisava e refazia as tabelas só com o que era novo. As linhas antigas, que só existiam ali, eram apagadas. Uma base vazia também apagava.

**A causa.** A proteção da seção 18 procura números que faltam. Na perda total, não falta nenhum.

**A correção.** Quando o manifesto não prova que a pasta veio dos registros atuais, cada linha das tabelas precisa existir no programa. Se uma não existe, a exportação recusa antes de escrever e orienta a usar outra pasta. Vale também com o manifesto ausente ou ilegível. Se os registros voltaram em outra ordem e nada se perderia, a pasta é refeita, como antes.

**O teste.** `aprendizado ultima copia`: cinco bases (vazia, nova pequena, nova maior, sem o fim e sem o começo) com oito estados da pasta, conferindo que nenhum arquivo muda. Falha em `aae37fc` e passa aqui. Dois testes antigos esperavam que a pasta de outra base fosse refeita. Eles passaram a exigir a recusa e a pasta intacta, porque aquele comportamento era o defeito.

**O que mais mudou**

| Arquivo | Mudança |
|---|---|
| `src/19`, `release-version.txt` | Número 528 |
| `src/40` | Hash dos estudos: `29015836216eb2ca`. A 527 entrou na tabela de builds conhecidas. Decisão, contagem e coorte iguais às da 527 |

**Tamanho.** O teste no Windows confere o limite de 2.097.152 bytes. Sobram cerca de 35 mil.

**Limites.** Uma linha editada à mão, fora do programa, em uma pasta sem manifesto, também faz a exportação recusar. É o lado seguro: basta escolher outra pasta. Não foi testado no computador do Kauan, com antivírus real nem com a chave de produção.

## 20. Publicação da build 528

31/12/2026. Autorizada pelo Kauan para o PR 57 em `b596ad4`. Um único merge (`6e894f9`), sem nada além do que foi testado. Os PRs 35, 36 e 37 foram encerrados sem merge.

| Conferido no canal | Resultado |
|---|---|
| Versão, nos dois formatos | 528, só paper trading |
| Assinatura, nos dois formatos | Válida, com a mesma chave das builds 526 e 527 |
| Tamanho do código | 2.062.434 bytes, 34.718 abaixo do limite antigo |
| SHA-256 do código | `f84b3ee9064be4148cadab722940e650a41bb4c78b03812eae6db501f8d37f8f` |
| Pacote compactado | 655.948 bytes, SHA-256 `08d492d1d189a05bbf334c1bb79a0af7a8ec752b2d4a5e1413b8b921bfa8c480`. Aberto, é igual ao código do formato antigo |
| Código | Os 140 arquivos de `src/` iguais aos da `main` |

**Instalar a 528:** os mesmos passos da [REVISAO-527](REVISAO-527.md#5-como-atualizar-a-526), conferindo **BUILD 528**. Depois de conferir saldo, posições e horas, troque o atualizador em **Configurações › Interface › Atualizador**. Para desfazer a troca, use `Restaurar-atualizador.cmd`.

**Ainda não testado:** o computador do Kauan, com antivírus real.
