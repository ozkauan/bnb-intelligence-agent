# P1.1, frente E: central de prontidão operacional

30/12/2026. Base: `ea63b34` (contratos da P1.1, sobre o PR 46). Sem merge, publicação, instalação nem número de build. Só dados fictícios.

## 1. O que existe agora

Uma aba **Prontidão** em Diagnósticos. Ela lê o que as outras partes medem, registra janelas de avaliação e mostra a resposta de cada critério, com o que foi medido, o que é exigido e a evidência. Não há nota geral nem percentual de prontidão: o pior critério decide.

As respostas possíveis de um critério são **Atende**, **Não atende**, **Insuficiente** e **Só no fim**. A conclusão é uma destas:

- **Bloqueado**: algum critério foi reprovado.
- **Dados insuficientes**: nenhum reprovado, mas falta evidência ou a janela não terminou.
- **Critérios atendidos**: exige revisão humana e não aprova nada.

Nenhum indicador autoriza dinheiro real. A página não compra, não vende e não muda opção, valor ou fila. Um teste lê o código e confere que nenhum outro arquivo usa a resposta dela.

## 2. Critérios (versão 1)

Os limites entram em um selo (`1-69fc7530c9`), guardado em cada janela. Se os limites mudarem depois do registro, a janela termina como insuficiente.

| Área | Exigido | De onde veio |
|---|---|---|
| Estabilidade seguida | 72 h sem interrupção na coorte | Decisão do Kauan, 27/12 |
| Estabilidade acumulada | 72 h de observação válida na coorte | Decisão do Kauan, 27/12 |
| Janela | Registrada antes, de 60, 75 ou 90 dias, com arquivo íntegro | Roadmap |
| Cobertura | 10 partes iguais, cada uma com 1/3 das horas em observação válida e 1/3 com o agente ligado | **Proposta** |
| Integridade financeira | Todas as conciliações corretas, no mínimo 30, e nenhuma falha de gravação aberta | **Proposta** |
| Recuperação | Todas as reaberturas íntegras, no mínimo 5, e nenhuma falha sem solução | **Proposta** |
| Cotações | 95% do tempo com preço utilizável, em 24 h de posição aberta. 95% das quedas vistas em 60 s, em 20 quedas | **Proposta** |
| Scanner | 90% dos pools comparáveis encontrados e 90% cotados em 120 s, em 300 pools | **Proposta** |
| Custos e execução | Toda conta refeita fecha, em 30 operações. Resultado acima de zero com rede cheia e uma tentativa perdida por ordem, em 90% das operações | Roadmap. A cobertura é **proposta** |
| Aprendizado | Todas as condições de ao menos uma pergunta, na coorte | Mínimos já escritos na P1 (frente G) |
| Amostra | 500 contratos diferentes, com entradas em 30 dias, e até 1% de vendas manuais | Roadmap (500). O resto é **proposta** |
| Rentabilidade | Limite inferior do retorno acima de zero, PF acima de 1,5, queda abaixo de 20%, segunda metade positiva, positivo sem o melhor contrato e com mais uma perda total | Roadmap. O último é **proposta** |

As propostas precisam da revisão do Kauan antes da primeira janela. Mudar depois é possível, mas não vale para janelas já registradas.

## 3. Proteção contra parada oportunista

| Tentativa de contornar | O que acontece |
|---|---|
| Encerrar quando está lucrando | Não existe comando para encerrar, estender ou apagar. O fim é fixado no registro |
| Decidir pelo resultado parcial | A central não mostra o parcial da janela, nem dá pista. O saldo continua visível no Portfólio, como sempre |
| Fechar o programa, desligar o agente ou mudar parâmetros depois do lucro | A parte seguinte fica sem cobertura, e a janela termina como insuficiente |
| Deixar perdas abertas ou sem desfecho | Contam como perda total. Vale também para posição que terminou em outra coorte ou sem coorte conhecida |
| Escolher um período bom do passado | Só contam operações abertas depois do registro |
| Tentar de novo até dar certo | A tentativa *k* usa erro de 0,05 / (k × (k + 1)). A soma de todas fica abaixo de 5% |
| Apagar ou alterar o registro | Arquivo encadeado por hash, com cópia no histórico permanente. A tentativa apagada continua contando |

O julgamento acontece sozinho, quando tudo que foi comprado na janela tem desfecho ou sete dias depois do fim. A resposta é gravada uma vez, com um resumo das operações usadas, e não é refeita.

## 4. Hipóteses verificadas

| Hipótese | Conclusão | Evidência |
|---|---|---|
| Parar no melhor dia aprova estratégias sem vantagem | **Confirmada, em simulação** | 2.000 estratégias de média zero, 60 dias, 10 operações por dia: 2,7% passam com data fixa e 13,4% passariam parando no melhor dia a partir do sexto. O nível nominal é 2,5% |
| O mesmo contrato comprado várias vezes aumenta a amostra | **Refutada como critério** | 600 compras em 100 contratos contam como 100 observações |
| Um dia muito bom prova vantagem | **Refutada como critério** | O retorno é avaliado por contrato e por dia, e vale o pior dos dois |
| A soma de 72 h vale como 72 h seguidas | **Refutada como critério** | São duas respostas separadas. 1.400 h somadas não aprovam a seguida |
| O agente tem vantagem depois dos custos | **Inconclusiva** | Não existe janela registrada nem amostra. Nada aqui muda isso |

## 5. Separação e dados

- Resultados por rede, versão, estratégia e coorte aparecem como **descritivos**, porque o período foi visto antes de ser escolhido. Posição que atravessou uma atualização aparece à parte.
- Solana e Ethereum aparecem como insuficientes: o agente só as observa e não simula operações nelas.
- As evidências das outras frentes chegam por `ReadyFeed`. Sem publicação, o critério mostra "sem medida".
- Antes da primeira janela nada é gravado. Com uma janela aberta, grava uma vez por hora em `estudos-cadeia/prontidao`, e na hora quando uma conta não fecha. Nenhuma consulta à rede.
- O diagnóstico exportado ganha `prontidao.txt` e `prontidao_resultados.csv`.

## 6. Testes

Sete grupos `p1.1 prontidao`: estatística, critérios, parada oportunista, registro, evidências, janela completa e isolamento do motor. Capturas `72-prontidao` em 1366×768, 1920×1080 e 1920×1080 a 150%.

`--decisoes` e `--decisoes-estudos`: idênticos à 527 nas 84.076 linhas. `--contrato`: `decisao` e `validacao` iguais aos da base, só `estudo` mudou. 

A suíte completa passou no Linux em 12 partes. Depois dela houve ajustes de texto, colunas e a espera pela base de aprendizado, e os grupos afetados foram refeitos e passaram. A execução no Windows é a do PR, e vale a dele.

## 7. Limites

- Os limites marcados como proposta não têm base em dados do projeto. São escolhas de prudência.
- 500 contratos em 60 dias exigem mais de oito compras diferentes por dia. No ritmo atual, uma janela pode terminar como insuficiente.
- As evidências de A, B, C e D só existem quando essas frentes entram na integração.
- As evidências das cotações e do scanner são do programa inteiro, não de uma carteira. A conciliação financeira é a da carteira da janela.
- A conta dos custos é separada por estratégia, não por carteira. Em uma janela com todas as estratégias, entram as operações de todas as carteiras.
- O critério de custos piores depende de **Execução simulada** ligada em Configurações. O registro avisa quando está desligada.
- O julgamento espera até duas horas pela leitura da base de aprendizado. Sem ela, esse critério termina como insuficiente.
- Quem controla o computador pode alterar os dois registros e refazer os hashes. A proteção evita engano e tentação, não uma fraude deliberada.
- A queda usa a ordem dos encerramentos e não mede a perda dentro de uma posição aberta.

## 8. Material que falta

O laboratório 45 do Claude Duet não está no projeto. Para compará-lo com estes critérios, preciso do ZIP original dele: relatório, código, parâmetros e saídas. Nada foi suposto sobre o conteúdo.

## 9. Decisões que dependem do Kauan

1. Aprovar ou ajustar os limites marcados como proposta.
2. Escolher quando registrar a primeira janela, e em qual carteira. O melhor momento é depois que as frentes A a D estiverem instaladas, porque mudar de versão com outra coorte interrompe a cobertura.
