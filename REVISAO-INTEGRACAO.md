# Relatório consolidado para a segunda revisão: builds 522, 523 e 524

27/12/2026. Somente simulação (paper trading). Resposta à revisão do ChatGPT sobre os PRs 9 a 14.

**Resultado:** os seis pontos e a dúvida da quarentena foram **confirmados**, reproduzidos e corrigidos, cada um com teste de regressão. Nenhum foi contestado. O portfólio e o cartão de PNL foram retestados e não tiveram defeito. As três builds passam juntas na suíte completa.

Nada foi publicado nem mesclado na `main`. A 521 e a validação de 72 horas não foram tocadas. O J7 real não foi conectado e o envio externo continua desativado. Stops, alvos e valores de entrada não mudaram.

## 1. O que está na integração

Branch `claude/integracao-522-524`, [PR 15](https://github.com/ozkauan/bnb-intelligence-agent/pull/15), em rascunho e marcado para não mesclar. Commit testado: `5663414`. O commit que traz este relatório muda só documentos.

| Build | PR | Commit | Windows |
|---|---|---|---|
| 522, cotações, quarentena, carteiras, viabilidade e fichas | [13](https://github.com/ozkauan/bnb-intelligence-agent/pull/13) | `2dfd13a`, mais `c39b022` só com testes | Passou |
| 523, J7 e narrativas | [10](https://github.com/ozkauan/bnb-intelligence-agent/pull/10) | `643f93d` | Passou |
| 524, portfólio | [9](https://github.com/ozkauan/bnb-intelligence-agent/pull/9) | `1da4c80` | Passou |
| 524, cartão de PNL | [11](https://github.com/ozkauan/bnb-intelligence-agent/pull/11) | `e0fa2f3` | Passou |
| 524, diagnósticos | [12](https://github.com/ozkauan/bnb-intelligence-agent/pull/12) | `c97c5b0` | Passou |
| 524, laboratório | [14](https://github.com/ozkauan/bnb-intelligence-agent/pull/14) | `7c37543` | Passou |

**Número final: 524**, em `release-version.txt` e no programa. A última publicada é a 521. A proposta é uma única publicação, sem lançar 522 e 523 separadamente. O motor é V7.4, porque as regras de compra da 522 mudaram em relação à V7.3 da 521.

O programa junto tem 1,19 MB. O limite do instalador é 2 MB.

## 2. Pontos da revisão

| Ponto | Veredito | Antes | Depois |
|---|---|---|---|
| 1. Acompanhamento com cotação recusada (522) | Confirmado | Na sequência A, B, A, a cotação antiga virava resultado do Shadow, dos retornos e das fichas. O par exato nem era conferido | A recusada é gravada com o motivo, e a mesma janela espera a próxima útil. Nada disso muda a carteira |
| 2. Coleta do scanner com preços descartados (522) | Confirmado | Qualquer resposta renovava a coleta, e a validação podia seguir sem cotação útil | Só conta cotação aceita e não congelada, com a hora original. Preço estável com atividade nova continua valendo |
| 3. Laboratório compra o que a 522 recusaria (524) | Confirmado | A mesma foto servia de fila e de confirmação | Espera outra leitura e expira em 45 s, como o motor e o replay |
| 4. Imposto desconhecido como zero (524) | Confirmado | Rejeitada sem imposto virava operação com lucro | "Sem dados", na compra e na venda. Zero verificado continua entrando |
| 5. Relatório anterior apagado (524) | Confirmado | Com o controle no nº 28 e o par nº 29 completo, o 29 era apagado | Um relatório completo nunca é substituído. Número, período e agenda são retomados do último da pasta |
| 6. Ausência de registro e ausência de narrativa (523 e 524) | Confirmado | Vínculo estável virava desconhecido depois de 61 min, e continuava "orgânico" por 59 min com a fonte desligada | A 523 grava a cobertura da fonte em `social_coverage.csv`, e a 524 só responde quando há cobertura |
| Quarentena com cópias | Confirmado como critério fraco | Três cópias da mesma resposta bastavam. Resposta vazia e queda de conexão não zeravam a contagem. A prova não envelhecia | Três observações diferentes em pelo menos 10 s, contagem reiniciada nas falhas e prova da BNB Chain com até 60 s |

Os testes novos dos pontos 1, 2, 5, 6 e da quarentena foram executados no código antigo e falharam nele. Nos pontos 3 e 4, o defeito foi reproduzido no código antigo, como descrito no relatório da parte.

### GoPlus e BNB Chain, opção A

O bloqueio continua, por decisão do Kauan. `divergencia_criador` registra as duas leituras, o endereço consultado, o bloco e as idades. Cada caso abre um estudo separado no Shadow. O laboratório e os diagnósticos não somam esses estudos às rejeições comuns. O monitor das posições abertas não depende dessa leitura. A GoPlus não informa a data do dado, então a idade registrada é a da consulta.

### Defeitos encontrados além da revisão, já corrigidos

- **522:** o replay também tratava imposto ausente como zero.
- **523:** os estudos sociais de preço aceitavam cotação recusada, como no ponto 1.
- **523:** a queda da fonte era marcada na hora em que foi percebida, e não no último sinal de vida.
- **523:** uma linha de token perdida no disco não era gravada de novo.
- **524:** o laboratório comprava com leitura de mais de 12 s, aceitava a volta de uma leitura antiga e ignorava a suspeita em outro pool do mesmo token.

## 3. Resultado por cenário

Todos no commit `5663414`, build 524.

| Cenário | Resultado | Onde |
|---|---|---|
| GMC, fila e confirmação idênticas (03:23:55 e 03:24:00) | Motor, replay e laboratório esperam. Sem mudança, a ordem expira | `524 lab revisao GMC` |
| GMC, mesmo preço e atividade nova | Os três compram | `524 lab revisao GMC` |
| GMC, compra histórica forçada | Reproduzida sem mudança | `524 lab revisao GMC` |
| GMC, foto do scanner repetida depois de 29,35 s | Recusada, e a posição continua aberta | `524 lab revisao GMC` |
| GMC, queda rápida verdadeira | Vende na hora | `524 lab revisao GMC` |
| GMC, linha do Shadow das 03:44:16 | Não preenche uma venda anterior | `524 lab revisao GMC` |
| Ave, sequência e custos da investigação | 45 verificações, nenhuma diferença. O stop continua legítimo | Teste avulso `InvestigacaoAve-522.cs` |
| Produtor real da 523 com leitor real da 524 | Acordo minuto a minuto em duas sessões, com queda, reinício, atraso e encerramento à força | `523+524` e `integracao cobertura social` |
| Compra, venda parcial e venda final | Histórico, caixa, portfólio, ficha e cartão mostram o mesmo resultado | `integracao mesmo resultado` |
| Cartão de PNL | PAPER MODE presente no arquivo salvo, valores ocultos não vazam e a carteira exibida é respeitada | `524 cartao arquivo final` |

Do caso GMC foram usados só os números públicos de mercado. Contrato e pool dos testes são fictícios.

## 4. Testes do conjunto

| Medida | Resultado |
|---|---|
| Suíte completa no Linux | 294.109 verificações, 89 grupos, nenhuma falha |
| Suíte completa no Windows | 294.133 verificações, 89 grupos, nenhuma falha. [Ver a execução](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52061909886) |
| Decisões do motor, 522 e conjunto | 84.076 linhas idênticas. 523 e 524 não mudam nenhuma compra |
| Decisões do motor, 521 e conjunto | 344 aprovações viram 339, e toda diferença é um bloqueio a mais |
| Teste longo | 30 encerramentos forçados e 2.400 passos aleatórios com 216 reinícios (4 das 10 sequências), sem perda. Interrompi as outras 6 por tempo |

### Falhas que apareceram no caminho

A primeira rodada do conjunto no Windows teve três grupos com falha. Uma rodada no Linux com a máquina sobrecarregada teve mais um. As quatro causas estavam nos testes, e nenhuma verificação foi retirada:

- **`523 cobertura`:** o teste lia um registro que o programa ainda tinha aberto, o que o Windows não permite.
- **`523 cotacao recusada`:** duas respostas no mesmo passo do relógio do Windows, de cerca de 15 ms, não têm ordem provável. Reproduzido com 0 ms de intervalo. Com 1 ms a recusa funciona. Consultas reais ao mesmo endereço ficam segundos distantes.
- **`523 conexao simulada`:** o teste conferia a entrega antes de ela acontecer em outra thread.
- **F12 durante uma venda manual:** a venda podia terminar antes de o teste apertar F12. O teste agora segura a resposta até o F12. Sem a trava do F12, ele falha.

O limite de tempo da verificação no GitHub subiu, porque a suíte soma três builds. `publicar.yml` não foi alterado.

## 5. Desempenho, memória e recursos gráficos

Mesma máquina Linux, com 1.000 tokens:

| Medida | 521 | 522 | Conjunto |
|---|---|---|---|
| Atualizar listas | 34,1 ms | 34,0 ms | 36,8 ms |
| Pintar a tela | 35,9 ms | 37,0 ms | 38,8 ms |
| Ciclo de avaliação | 422 ms | 410 ms | 441 ms |
| Memória depois de 300 trocas de tela | +645 KB | +733 KB | +844 KB |

No Windows, um teste novo abre as 43 telas e o editor do cartão oito vezes. Depois da segunda volta, os objetos GDI ficaram em 174, os objetos USER em 683, e a memória cresceu 5 KB. A troca de tela mais lenta levou 59 ms.

Os servidores do GitHub variam bastante. O tempo de pintura com 1.000 tokens foi de 33 a 108 ms entre as rodadas, e o maior valor é da própria 521. Por isso a comparação de tempo usa a mesma máquina.

## 6. Carteiras e históricos

A 521 publicada gravou uma pasta completa com dados fictícios: nove carteiras, vendas parciais, posições abertas, observações, estudo do Shadow, replay e configurações. Depois:

1. O conjunto abriu, percorreu telas e salvou essa pasta.
2. Os 1.612 valores gravados pela 521 foram comparados. Só mudou o carimbo de revisão de cada carteira, que muda em todo salvamento.
3. O replay manteve todo o conteúdo anterior.
4. A 521 abriu de novo a pasta salva pelo conjunto e leu os mesmos saldos, posições, históricos e configurações.

Carteiras gravadas pelas builds 501, 506, 510 e 515 também abrem, na suíte normal. Os arquivos novos ficam separados dos antigos.

## 7. O que ainda não foi provado

- **Fontes reais.** DEX Screener, GoPlus, Honeypot.is e RPC foram simulados.
- **J7 real.** Só há um servidor simulado, baseado na documentação pública. O primeiro acesso autorizado pode mostrar diferenças de formato.
- **Computador do Kauan e uso prolongado.** As 72 horas da versão nova só podem começar depois da publicação.
- **Pasta real do Kauan.** A compatibilidade foi testada com dados fictícios. Vale guardar uma cópia da pasta de dados antes de atualizar.
- **Ordem das cotações.** O DEX Screener não informa a hora do preço. Se endereços diferentes trazem respostas distintas e nada indica a ordem, vale a consulta mais recente depois de 15 segundos.
- **Uma falha antiga sem causa provada.** O grupo `impostos` falhou uma vez durante o trabalho na 522 e não se repetiu. O teste agora mostra o estado da fonte se voltar a acontecer.
- **Resultado financeiro.** Nenhum teste mostra que as estratégias dão lucro.

## 8. Antes de publicar

1. Terminar as 72 horas da 521 e guardar o diagnóstico completo.
2. Receber a segunda revisão do ChatGPT.
3. Ter a autorização do Kauan.

A publicação recomeça a validação de 72 horas, agora na 524. O roteiro mais simples é publicar só a integração. Os PRs separados ficam para leitura.

## 9. Detalhes por parte

- [522](REVISAO-522.md), seção 13
- [523](REVISAO-523.md), seção 8
- 524: [portfólio](REVISAO-524-PORTFOLIO.md), [cartão](REVISAO-524-CARTAO.md), [diagnósticos](REVISAO-524-DIAGNOSTICOS.md) e [laboratório](REVISAO-524-LABORATORIO.md)
- Testes do conjunto: `tests/Integracao.cs` e `tests/Integracao523524.cs`
