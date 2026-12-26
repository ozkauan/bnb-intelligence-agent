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
| Compra manual com poderes críticos do dono | Reproduzido: comprou com `hidden_owner` ativo | Usa os mesmos bloqueios de contrato da compra automática (ver segunda rodada) e audita o contrato antes de comprar |
| Troca de pool durante a compra manual | Leitura | O par e a DEX escolhidos ficam fixos. Se o preço vier de outro pool, a compra é recusada |
| Crescimento de volume antigo | Reproduzido: seguia em +25% por cerca de 15s depois de o volume cair | Sempre compara o volume atual com uma leitura de 25s a 5min atrás. Sem volume, fica desconhecido |
| Renovação do imposto de venda no fallback | Leitura | Imposto reserva não conta mais como renovado. O Honeypot.is é tentado como segunda fonte |
| Venda com imposto desconhecido tratado como zero | Reproduzido: vendeu | A venda é recusada. Se usar o último imposto conhecido, a tela avisa |
| F12 não cancelava ordem manual em andamento | Leitura | F12, "Pausar tudo" e "Parar agente" cancelam compras e vendas em andamento |
| Recuperação das carteiras por backup | Reproduzido: um arquivo danificado travava tudo | Recupera da cópia mais nova entre a anterior e as diárias (7 dias). O arquivo danificado é guardado. Sem cópia legível, bloqueia e não sobrescreve |
| Consistência entre posições, compras, vendas e saldo | Leitura: a verificação era parcial | Reconcilia caixa, custo aberto, recebimentos e resultado fechado. Se não fechar, bloqueia compras |
| Falha no arquivo de replay afetava posições | Reproduzido: bloqueava tudo | O replay falha sozinho e tenta de novo. A gestão de posições continua |

Testes automáticos em todos os PRs: vêm do PR 2, já incluído aqui, e agora também rodam `tests/`.

## Problemas encontrados além da lista

| Problema | Correção |
|---|---|
| Pool original com liquidez zerada era descartado, e a posição ficava aberta para sempre, sem mostrar a perda (reproduzido) | A posição fica com valor desconhecido e só é encerrada a zero quando a BNB Chain confirma que o pool está vazio (ver segunda rodada) |
| Permissões ausentes na resposta do GoPlus contavam como ausência de risco | Viram "Permissões não verificadas" e impedem a entrada automática |
| HTTP 429 de um serviço não pausava as outras chamadas ao mesmo serviço | Pausa compartilhada por serviço. Respeita `Retry-After` (até 15min); sem ele, espera de 10s a 120s |
| Uma falha de gravação parava também as saídas até reiniciar | Tenta gravar de novo a cada 20s. As saídas voltam; as compras esperam a sua liberação |
| Erro em uma carteira interrompia as outras | Cada carteira é isolada |
| Erros inesperados não deixavam registro | Vão para o arquivo de falhas, só com tipo e local do erro, sem mensagens nem caminhos |
| Posição sem preço ou imposto não chamava atenção | O monitor mostra "SEM PRECO OU IMPOSTO" |

## Segunda rodada: revisão do ChatGPT

Conferi cada ponto no código. **Todos se confirmaram** e foram corrigidos.

| Ponto | O que mudou |
|---|---|
| **BookIssue** desligava a conferência inteira por uma operação antiga incompleta | Só fica de fora o que depende da operação incompleta. As demais são conferidas uma a uma. Operação das builds atuais sem contrato ou resultado é erro, não "antiga" |
| **Legado/manual** não era conferida | É conferida ao abrir, e a compra manual exige que ela feche |
| **Drained** registrava perda com três leituras da mesma fonte | Na primeira leitura zerada, a posição fica com valor desconhecido e as entradas relacionadas são bloqueadas. Três zeros seguidos só autorizam consultar a BNB Chain. A perda exige saldo vazio no próprio pool, lido há no máximo 60s |
| Dado ausente não reiniciava a contagem, e liquidez negativa contava como zero | Ausência, par que não veio na resposta e falha da fonte reiniciam a contagem. Liquidez negativa vira dado ausente |
| Cotação positiva antiga valia durante a investigação | Deixa de valer na primeira leitura zerada |
| Replay | Grava a suspeita e segue a mesma regra: não vende nem avalia até a confirmação |
| **ManualGate** permitia dados desconhecidos | Foi removido. `ContractGate` é a única validação de contrato, para compra manual e automática. Cobre os dez casos da tabela da revisão |
| **Recover** preferia o `.bak` | Escolhe a cópia legível mais nova, por um número de revisão salvo na carteira. Arquivos antigos, sem esse número, usam a data do arquivo |
| **Recover** podia recriar a carteira com todas as cópias ilegíveis | Se houver vestígio de dados anteriores, bloqueia, avisa e não grava nada |
| **RefreshExact** deixava usar cotação guardada | Compra e venda manuais só seguem com cotação obtida naquela ordem |
| **DailyCopy** não tentava de novo | Só marca o dia depois de gravar. Em caso de falha, tenta de novo após 1 minuto |

### Decisões que merecem atenção

- **Pool vazio** significa menos de 0,0005 BNB ou US$ 0,50 do token com que o pool paga. Para outros tokens, só o resíduo mínimo que um pool sempre guarda. O valor é registrado como zero, então a perda pode ficar maior que a real em até esse limite.
- **Pools sem contrato próprio** (identificados por 32 bytes) não podem ser confirmados assim. A posição fica com valor desconhecido.
- **Uma posição em suspeita sem confirmação trava novas compras na mesma carteira**, porque o risco total fica desconhecido. A tela mostra "LIQUIDEZ SUSPEITA" e o motivo.
- **Concentração de holders** continua sendo filtro só do modo automático, por ser um limite escolhido na estratégia.
- **Caixa anterior à build 501:** todas as builds publicadas, desde a 501, gravam contrato e resultado. Se uma carteira tiver operações mais antigas e incompletas, a diferença de caixa é medida uma única vez e avisada. Qualquer diferença posterior aparece.
- Carteira ilegível e sem cópias bloqueia a simulação inteira, não só ela, até ser resolvida.

## Testes

`tests/Resistencia.cs` roda o próprio agente contra um servidor local que imita as APIs. As carteiras antigas usadas em `tests/LivrosAntigos.cs` foram gravadas pelo próprio código das builds 501, 506, 510 e 515, com preços inventados. Os dados falsos existem só nos testes: o desvio de rede fica desligado no aplicativo, e `tests/` não é enviado ao atualizador.

Cenários do plano: internet fora, GoPlus fora, DEX Screener fora, RPC fora, HTTP 429, encerramento inesperado, reinício com posições, virada do dia, perda de quase toda a liquidez, imposto subindo durante a posição e dois pools para o mesmo contrato.

Resultados do código depois da segunda rodada:

| Rodada | Resultado |
|---|---|
| Windows (GitHub Actions): compilação, auto-teste e versão curta | Passou, 9.313 verificações em 138s |
| Linux (mono): auto-teste e versão curta | Passou, 9.313 verificações |
| Linux: versão longa | Passou, 108.818 verificações em 11min33s |
| Encerramentos forçados durante gravação (longa) | 30, com as 834 operações confirmadas preservadas |
| Falhas aleatórias (longa) | 6.000 passos, 485 reinícios, nenhuma divergência de saldo |

Para rodar no Windows, veja os comandos em `.github/workflows/verificar.yml`. `Testes.exe --longo` faz a versão demorada.

## O que não foi verificado

- **72 horas seguidas de uso real.** O teste longo simula operações e reinícios em ritmo acelerado; não substitui o relógio.
- **APIs reais.** O ambiente em que isto foi desenvolvido não acessa DEX Screener, GoPlus, Honeypot.is nem RPC.
- **Rentabilidade.** Nada aqui mostra que o agente tem vantagem estatística.

## Limites que continuam

- Se o par some das respostas, em vez de aparecer com liquidez zero, a posição fica aberta com aviso. A leitura do pool na BNB Chain só é usada depois de leituras zeradas.
- O replay só conhece a suspeita de liquidez dos tokens que o agente tinha em carteira. Se o replay escolher outro token, vale só o que foi capturado.
- A confirmação usa um único nó público da BNB Chain.
- O último imposto conhecido não vence. Ele aparece identificado como tal.
- Compactar as capturas do replay ocorre na thread da tela e pode travar a janela por instantes com arquivos grandes.
- Os registros de diagnóstico param ao chegar a 1 GiB.
- F12 desliga scanner e saídas também para a próxima abertura do programa.
- Apagar à mão só o arquivo de uma carteira não a zera mais: ela volta da cópia.
- Permissões e impostos vêm de terceiros (GoPlus e Honeypot.is). São evidência indireta, não prova do que o contrato fará.
- O teste do PR só impede o merge se a `main` tiver uma regra de proteção que o exija.

## Pontos para a nova revisão do ChatGPT

1. `Dust` e `PoolReserve`: os limites de pool vazio são razoáveis?
2. `BookIssue`: o trecho antigo incompleto ainda pode esconder alguma inconsistência nova?
3. `ContractGate`: falta algum bloqueio obrigatório?
4. Uma posição suspeita e nunca confirmada deve travar a carteira por tempo indeterminado, como agora, ou ter um prazo e um estado próprio nas estatísticas?
