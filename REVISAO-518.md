# V7.3, Build 518: auditoria, correções e estabilidade

Corresponde à "Build 516" do plano. O número mudou porque 516 já é o PR 4 (replay) e 517 o PR 5 (divisão do código).
Base: Build 516 (`9060faf`). Continua somente paper trading. Próximas etapas: [ROADMAP.md](ROADMAP.md).

**Mesclar este PR na `main` publica a build 518 para os usuários.**

## Mudança de coorte

O motor passou de `V7.2` para `V7.3` porque a regra de entrada mudou: um token cujas permissões de dono não foram informadas não é mais comprado automaticamente, e o crescimento de volume é calculado de outra forma. Os resultados anteriores continuam no histórico e não são somados aos novos.

## Lista do plano: o que foi confirmado no código

Todos os nove defeitos listados existiam. A coluna "Prova" diz se o defeito foi reproduzido rodando a build 516 ou só confirmado pela leitura do código.

| Item | Prova | Correção |
|---|---|---|
| Compra manual com poderes críticos do dono | Reproduzido: comprou com `hidden_owner` ativo | Bloqueia alerta crítico, mint, blacklist, poderes do dono, honeypot não verificado e impostos desconhecidos. Audita o contrato antes de comprar |
| Troca de pool durante a compra manual | Leitura | O par e a DEX escolhidos ficam fixos. Se o preço vier de outro pool, a compra é recusada |
| Crescimento de volume antigo | Reproduzido: seguia em +25% por cerca de 15s depois de o volume cair | Sempre compara o volume atual com uma leitura de 25s a 5min atrás. Sem volume, fica desconhecido |
| Renovação do imposto de venda no fallback | Leitura | Imposto reserva não conta mais como renovado. O Honeypot.is é tentado como segunda fonte |
| Venda com imposto desconhecido tratado como zero | Reproduzido: vendeu | A venda é recusada. Se usar o último imposto conhecido, a tela avisa |
| F12 não cancelava ordem manual em andamento | Leitura | F12, "Pausar tudo" e "Parar agente" cancelam compras e vendas em andamento |
| Recuperação das carteiras por backup | Reproduzido: um arquivo danificado travava tudo | Recupera da cópia anterior ou das cópias diárias (7 dias). O arquivo danificado é guardado. Sem cópia legível, bloqueia e não sobrescreve |
| Consistência entre posições, compras, vendas e saldo | Leitura: a verificação era parcial | Reconcilia caixa, custo aberto, recebimentos e resultado fechado. Se não fechar, bloqueia compras |
| Falha no arquivo de replay afetava posições | Reproduzido: bloqueava tudo | O replay falha sozinho e tenta de novo. A gestão de posições continua |

Testes automáticos em todos os PRs: vêm do PR 2, já incluído aqui, e agora também rodam `tests/`.

## Problemas encontrados além da lista

| Problema | Correção |
|---|---|
| Pool original com liquidez zerada era descartado, e a posição ficava aberta para sempre, sem mostrar a perda (reproduzido) | Três leituras zeradas do par original, com 10s ou mais no total, encerram a posição a zero. Falta de dado continua sendo "desconhecido" |
| Permissões ausentes na resposta do GoPlus contavam como ausência de risco | Viram "Permissões não verificadas" e impedem a entrada automática |
| HTTP 429 de um serviço não pausava as outras chamadas ao mesmo serviço | Pausa compartilhada por serviço. Respeita `Retry-After` (até 15min); sem ele, espera de 10s a 120s |
| Uma falha de gravação parava também as saídas até reiniciar | Tenta gravar de novo a cada 20s. As saídas voltam; as compras esperam a sua liberação |
| Erro em uma carteira interrompia as outras | Cada carteira é isolada |
| Erros inesperados não deixavam registro | Vão para o arquivo de falhas, só com tipo e local do erro, sem mensagens nem caminhos |
| Posição sem preço ou imposto não chamava atenção | O monitor mostra "SEM PRECO OU IMPOSTO" |

## Testes

`tests/Resistencia.cs` roda o próprio agente contra um servidor local que imita as APIs. Os dados falsos existem só nos testes: o desvio de rede fica desligado no aplicativo, e `tests/` não é enviado ao atualizador.

Cenários do plano: internet fora, GoPlus fora, DEX Screener fora, RPC fora, HTTP 429, encerramento inesperado, reinício com posições, virada do dia, perda de quase toda a liquidez, imposto subindo durante a posição e dois pools para o mesmo contrato.

| Rodada no Linux (mono) | Resultado |
|---|---|
| Auto-teste do aplicativo | Passou |
| Versão curta: 11 grupos | Todos passaram, 9.210 verificações |
| Versão longa: 11 grupos | Todos passaram, 108.730 verificações em 10min31s |
| Encerramentos forçados durante gravação (longa) | 30, com as 900 operações confirmadas preservadas |
| Falhas aleatórias (longa) | 6.000 passos, 493 reinícios, nenhuma divergência de saldo |

No Windows (GitHub Actions), a compilação, o auto-teste e a versão curta passaram: 9.210 verificações em 123s. A primeira rodada no Windows falhou por causas do próprio teste (servidor falso e janela sem laço de mensagens); só `tests/` mudou depois dela. A versão longa rodou apenas no Linux, antes desse ajuste nos testes.

Para rodar no Windows, veja os comandos em `.github/workflows/verificar.yml`. `Testes.exe --longo` faz a versão demorada.

## O que não foi verificado

- **72 horas seguidas de uso real.** O teste longo simula operações e reinícios em ritmo acelerado; não substitui o relógio.
- **APIs reais.** O ambiente em que isto foi desenvolvido não acessa DEX Screener, GoPlus, Honeypot.is nem RPC.
- **Rentabilidade.** Nada aqui mostra que o agente tem vantagem estatística.

## Limites que continuam

- Se o par some das respostas, em vez de aparecer com liquidez zero, a posição fica aberta com aviso. Resolver exige ler as reservas do pool na blockchain (próxima etapa).
- O último imposto conhecido não vence. Ele aparece identificado como tal.
- Compactar as capturas do replay ocorre na thread da tela e pode travar a janela por instantes com arquivos grandes.
- Os registros de diagnóstico param ao chegar a 1 GiB.
- F12 desliga scanner e saídas também para a próxima abertura do programa.
- Apagar à mão só o arquivo de uma carteira não a zera mais: ela volta da cópia.
- Permissões e impostos vêm de terceiros (GoPlus e Honeypot.is). São evidência indireta, não prova do que o contrato fará.
- O teste do PR só impede o merge se a `main` tiver uma regra de proteção que o exija.

## Pontos para a revisão do ChatGPT

1. `BookIssue`: a tolerância da reconciliação aceita carteiras antigas legítimas?
2. `Drained`: três leituras em 10s bastam para dar a posição como perdida, ou a API pode zerar por engano por mais tempo?
3. `ManualGate`: há algum risco que deveria bloquear a compra manual e hoje só avisa?
4. `Recover`: há algum caso em que uma cópia antiga substitui dados mais novos ainda legíveis?
