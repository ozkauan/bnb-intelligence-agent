# Recuperação e reversão

Atualizado em 02/01/2027. O que fazer quando algo dá errado, sem perder o histórico.

**Antes de qualquer passo:** feche o programa e copie a pasta `%LOCALAPPDATA%\BNBIntelligenceAgentV2` inteira. Nenhum agente mexe nessa pasta sem o Kauan pedir.

## No computador

| Problema | O que fazer |
|---|---|
| Versão nova com defeito | Feche o programa e execute `Restaurar-versao.cmd`, na pasta do aplicativo. Ele volta ao código anterior à última atualização e não reinstala a versão rejeitada. Os dados não são apagados |
| Computador desligou durante a atualização | Abra de novo. O atualizador 2 conclui a troca ou volta à versão que funcionava. O antigo reinstala, mas pode perder a versão anterior guardada |
| Atualizador novo com defeito | Feche o programa e execute `Restaurar-atualizador.cmd`, na pasta do aplicativo. A versão instalada e os dados não mudam |
| Arquivo de carteira danificado ou ausente | O programa recupera sozinho da cópia `.bak` ou das cópias diárias de 7 dias, avisa na tela e guarda o original. Operações posteriores à cópia podem faltar |
| O mesmo, com o diário financeiro, a partir da 529 | As operações que faltam na cópia voltam pelo diário (`.json.diario`), e o aviso diz quantas. Se não houver prova de que nada falta, a carteira mantém posições e saídas e **não compra** até a pessoa decidir em Portfólio › Histórico › Integridade |
| Nenhuma cópia legível, mas o diário está inteiro (529) | Com o arquivo ilegível no lugar, o programa pergunta se deve recriar a carteira pelo diário e guarda o ilegível. Sem arquivo nem cópia, ela volta sozinha pelo diário. Para começar do zero de propósito, mova também o `.diario` |
| Fechar com o disco recusando gravação (529) | A operação fica no diário ou na cópia de emergência, na pasta temporária do usuário, e volta na próxima abertura. Só pergunta se nenhum dos dois aceitou |
| Entender um caso de integridade (529) | Os arquivos originais ficam em `evidencias-integridade/`, com SHA-256. O programa nunca apaga essa pasta. Ela tem dados de operações: não envie ao repositório |
| Nenhuma cópia legível | O programa não recria nada. Restaure a pasta de um backup |
| Falta de espaço | Libere espaço. Os registros voltam, e o trecho perdido aparece como omitido e interrompe a validação |
| Hora do Windows errada | Feche o programa, sincronize a hora e abra de novo. A partir da 524, o programa corrige as comparações com a rede e avisa |
| Voltar de motor (V7.4 para V7.3) | As carteiras abrem, testado com dados fictícios. As operações seguintes são de outra coorte |
| Voltar da 529 para a 527 ou a 526 | As carteiras abrem iguais: o formato não mudou, e o diário é um arquivo à parte, que elas ignoram. Ao atualizar de novo, as operações feitas sem o diário são conferidas e registradas. Testado com as versões 527 e 526 compiladas, dados fictícios |
| Voltar da 530 para a 529 | `Restaurar-versao.cmd`. A carteira da BNB, o histórico e a observação acumulada continuam, e as 72 horas seguidas recomeçam. A 529 ignora `redes-paper/`: posições de Solana e Ethereum ficam sem venda até a 530 voltar. Testado com dados fictícios e o código publicado da 529 em `tests/atualizador/Grupo-publicada.ps1` |
| Voltar da 529 para a 528 | Carteiras, posições, histórico, 5 GB e observação acumulada continuam. A versão antiga não conhece a prova de equivalência do código novo, então abre a coorte do próprio código, e as 72 horas seguidas recomeçam. Reinstalar a versão nova segue nessa coorte. Testado com dados fictícios e o código publicado da 528 em `tests/atualizador/Grupo-publicada.ps1` |
| Voltar da 528 para a anterior | `Restaurar-versao.cmd` volta à versão que estava instalada antes. Carteiras, histórico e observação acumulada continuam, e as 72 horas seguidas recomeçam. Testado com dados fictícios da 526 e da 527 |
| Voltar da 527 para a 526 | A 526 ignora a pasta `estudos-cadeia/`, e nada nela é apagado. Carteiras, histórico e observação acumulada continuam. As 72 horas seguidas recomeçam, testado com dados fictícios. Passos em [REVISAO-527](../../REVISAO-527.md#6-como-voltar-à-526) |
| Voltar da 526 para a 525 | A build anterior ignora a pasta `historico/`, e nada nela é apagado. As carteiras abrem iguais e as 72 horas recomeçam, testado com dados fictícios. Passos em [REVISAO-526](../../REVISAO-526.md#6-como-voltar-à-525) |

`F12` para tudo no aplicativo.

## No canal de publicação

O workflow recusa número igual ou menor que o publicado. Para desfazer uma versão:

1. Abra um PR que reverta o commit, com número **maior** em `release-version.txt` e em `BuildNumber`.
2. Espere a suíte do Windows e a autorização do Kauan.
3. Faça o merge. O conteúdo antigo sai com número novo.

**Código acima de 2 MiB:** quem tem o atualizador antigo continua em `update.json`, parado na versão de transição. Nunca apague esse arquivo. Uma correção para essas pessoas precisa ter até 2 MiB, trazer o atualizador 2 e número maior que o dos dois formatos.

Se o workflow falhar, nada chega aos usuários e o canal continua na versão anterior.

## No repositório

- Nunca reescreva a `main` nem a branch `updates`. O histórico público só muda com autorização do Kauan.
- Trabalho perdido em uma sessão: procure a branch no GitHub. O que não teve push não existe.
- PR experimental com defeito: feche ou corrija na própria branch. Ele não afeta quem usa o programa.
