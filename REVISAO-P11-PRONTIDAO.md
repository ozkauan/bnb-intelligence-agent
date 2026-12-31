# P1.1, frente E: central de prontidão operacional

31/12/2026. Base: `07ed405` (integração da P1.1, sobre o PR 46). A seção 8 traz a revisão feita com o laboratório 45. Sem merge, publicação, instalação nem número de build. Só dados fictícios.

## 1. O que existe agora

Uma aba **Prontidão** em Diagnósticos. Ela lê o que as outras partes medem, registra janelas de avaliação e mostra a resposta de cada critério, com o que foi medido, o que é exigido e a evidência. Não há nota geral nem percentual de prontidão: o pior critério decide.

As respostas possíveis de um critério são **Atende**, **Não atende**, **Insuficiente** e **Só no fim**. A conclusão é uma destas:

- **Bloqueado**: algum critério foi reprovado.
- **Dados insuficientes**: nenhum reprovado, mas falta evidência ou a janela não terminou.
- **Critérios atendidos**: exige revisão humana e não aprova nada.

Nenhum indicador autoriza dinheiro real. A página não compra, não vende e não muda opção, valor ou fila. Um teste lê o código e confere que nenhum outro arquivo usa a resposta dela.

## 2. Critérios (versão 2)

Os limites entram em um selo (`2-206ff32fd0`), guardado em cada janela. Se os limites mudarem depois do registro, a janela termina como insuficiente. A versão 1 (`1-69fc7530c9`) nunca foi publicada nem usada em uma janela.

| Área | Exigido | De onde veio |
|---|---|---|
| Estabilidade seguida | 72 h sem interrupção na coorte | Decisão do Kauan, 27/12 |
| Estabilidade acumulada | 72 h de observação válida na coorte | Decisão do Kauan, 27/12 |
| Janela | Registrada antes, de 60, 75 ou 90 dias, com arquivo íntegro | Roadmap |
| Uma versão só | Nenhuma operação do período comprada com outras regras | **Proposta**, laboratório 45 |
| Cobertura | 10 partes iguais, cada uma com 1/3 das horas em observação válida e 1/3 com o agente ligado. Tempo com as compras paradas pelo limite de queda não conta | **Proposta** |
| Integridade financeira | Todas as conciliações corretas, no mínimo 30, e nenhuma falha de gravação aberta | **Proposta** |
| Recuperação | Todas as reaberturas íntegras, no mínimo 5, e nenhuma falha sem solução | **Proposta** |
| Cotações | 95% do tempo com preço utilizável, em 24 h de posição aberta. 95% das quedas vistas em 60 s, em 20 quedas | **Proposta** |
| Scanner | 90% dos pools comparáveis encontrados e 90% cotados em 120 s, em 300 pools | **Proposta** |
| Custos e execução | Toda conta refeita fecha, em 30 operações. Resultado acima de zero com rede cheia e uma tentativa perdida por ordem, em 90% das operações. As não calculadas entram como perda total | Roadmap. A cobertura é **proposta** |
| Aprendizado | Todas as condições de ao menos uma pergunta, na coorte | Mínimos já escritos na P1 (frente G) |
| Amostra | 500 contratos diferentes, com entradas em 30 dias, e até 1% de vendas manuais | Roadmap (500). O resto é **proposta** |
| Desfecho | Até 5% das operações sem desfecho. Todas contam como perda total | **Proposta**, laboratório 45 |
| Criador | Conhecido em 90% das operações | **Proposta**, laboratório 45 |
| Rentabilidade | Limite inferior do retorno acima de zero, no pior caso entre agrupar por contrato, criador, dia e semana. PF acima de 1,5, queda abaixo de 20%, segunda metade positiva, positivo sem o melhor contrato e com mais uma perda total | Roadmap. O último é **proposta** |

As propostas precisam da revisão do Kauan antes da primeira janela. Mudar depois é possível, mas não vale para janelas já registradas.

## 3. Proteção contra parada oportunista

| Tentativa de contornar | O que acontece |
|---|---|
| Encerrar quando está lucrando | Não existe comando para encerrar, estender ou apagar. O fim é fixado no registro |
| Decidir pelo resultado parcial | A central não mostra o parcial da janela, nem dá pista. O saldo continua visível no Portfólio, como sempre |
| Fechar o programa, desligar o agente ou mudar parâmetros depois do lucro | A parte seguinte fica sem cobertura, e a janela termina como insuficiente |
| Trocar as regras no meio e deixar de fora o que elas compraram | Uma única operação de outra coorte no período já impede a aprovação |
| Deixar perdas abertas ou sem desfecho | Contam como perda total. Acima de 5%, a janela não conclui. Vale também para posição que terminou em outra coorte ou sem coorte conhecida |
| Escolher um período bom do passado | Só contam operações abertas depois do registro |
| Tentar de novo até dar certo | A tentativa *k* usa erro de 0,05 / (k × (k + 1)). A soma de todas fica abaixo de 5% quando as operações são independentes. Ver o limite na seção 8 |
| Apagar ou alterar o registro | Arquivo encadeado por hash, com cópia no histórico permanente. A tentativa apagada continua contando |

O julgamento acontece sozinho, quando tudo que foi comprado na janela tem desfecho ou sete dias depois do fim. A resposta é gravada uma vez, com um resumo das operações usadas, e não é refeita.

## 4. Hipóteses verificadas

| Hipótese | Conclusão | Evidência |
|---|---|---|
| Parar no melhor dia aprova estratégias sem vantagem | **Confirmada, em simulação** | 2.000 estratégias de média zero, 60 dias, 10 operações por dia: 2,7% passam com data fixa e 13,4% passariam parando no melhor dia a partir do sexto. O nível nominal é 2,5% |
| O mesmo contrato comprado várias vezes aumenta a amostra | **Refutada como critério** | 600 compras em 100 contratos contam como 100 observações |
| Um dia muito bom prova vantagem | **Refutada como critério** | O retorno é avaliado por contrato, criador, dia e semana, e vale o pior |
| A soma de 72 h vale como 72 h seguidas | **Refutada como critério** | São duas respostas separadas. 1.400 h somadas não aprovam a seguida |
| O agente tem vantagem depois dos custos | **Inconclusiva** | Não existe janela registrada nem amostra. Nada aqui muda isso |

## 5. Separação e dados

- Resultados por rede, versão, estratégia e coorte aparecem como **descritivos**, porque o período foi visto antes de ser escolhido. Posição que atravessou uma atualização aparece à parte.
- Solana e Ethereum aparecem como insuficientes: o agente só as observa e não simula operações nelas.
- As evidências das outras frentes chegam por `ReadyFeed`. Sem publicação, o critério mostra "sem medida".
- Antes da primeira janela nada é gravado. Com uma janela aberta, grava uma vez por hora em `estudos-cadeia/prontidao`, e na hora quando uma conta não fecha. Nenhuma consulta à rede.
- O diagnóstico exportado ganha `prontidao.txt` e `prontidao_resultados.csv`.

## 6. Testes

Nove grupos `p1.1 prontidao`: estatística, critérios, parada oportunista, registro, evidências, janela completa, isolamento do motor, casos do validador e mundos fictícios. Capturas `72-prontidao` em 1366×768, 1920×1080 e 1920×1080 a 150%.

`Testes.exe --prontidao 10000` refaz a tabela da seção 8, com sementes fixas. Aceita também os mundos e o número da tentativa, como em `--prontidao 3000 Z3,Z9 2`.

`--decisoes` e `--decisoes-estudos`: idênticos à 527 nas 84.076 linhas. `--contrato`: `decisao` e `validacao` iguais aos da base, só `estudo` mudou. A execução completa no Windows é a do PR, e vale a dele.

Dois testes da versão 1 esperavam "Não atende" quando o intervalo inclui zero. Eles agora esperam "Insuficiente", porque o critério mudou. Nenhum dos dois estados aprova.

## 7. Limites

- Os limites marcados como proposta não têm base em dados do projeto. São escolhas de prudência.
- 500 contratos em 60 dias exigem mais de oito compras diferentes por dia. No ritmo atual, uma janela pode terminar como insuficiente.
- As evidências de A, B, C e D só existem quando essas frentes entram na integração.
- As evidências das cotações e do scanner são do programa inteiro, não de uma carteira. A conciliação financeira é a da carteira da janela.
- A conta dos custos é separada por estratégia, não por carteira. Em uma janela com todas as estratégias, entram as operações de todas as carteiras.
- O critério de custos piores depende de **Execução simulada** ligada em Configurações. O registro avisa quando está desligada.
- O julgamento espera até duas horas pela leitura da base de aprendizado. Sem ela, esse critério termina como insuficiente.
- O endereço do criador vem da consulta de segurança feita na compra. Quantas compras reais trazem esse dado ainda não foi medido. Abaixo de 90%, a janela termina como insuficiente.
- A margem por semana usa poucos grupos: nove em 60 dias. Uma dependência mais forte que a dos mundos testados erra mais.
- Quem controla o computador pode alterar os dois registros e refazer os hashes. A proteção evita engano e tentação, não uma fraude deliberada.
- A queda usa a ordem dos encerramentos e não mede a perda dentro de uma posição aberta.

## 8. Laboratório 45 do Duet: o que foi conferido

Recebido em 31/12, com relatório, protocolo, código em Python, 25 casos e tabelas. As somas SHA-256 conferem. Nada do pacote foi executado. O gerador de coortes e os casos foram reescritos em C# (`tests/ProntidaoMundos.cs`) e julgados pelo código da central.

**Limite da comparação:** tudo é fictício. A forma dos ganhos vem de um replay público da Solana, e a força da dependência é suposição do laboratório. Isso mede o juiz, não o agente.

### Erro medido

10.000 janelas por mundo, de 60, 75 ou 90 dias, com 500 operações cada. As demais evidências são perfeitas, então só o resultado decide. "Roteiro" são as dez condições do ROADMAP como o laboratório as leu.

| Mundo fictício | Vantagem | Roteiro, todo dia | Roteiro, no fim | Central, no fim | Limite, versão 1 | Limite, versão 2 |
|---|---|---|---|---|---|---|
| Z1: Sem vantagem, independente | não | 32,80% | 0,04% | **0,04%** | até 2,32% | 1,37% |
| Z2: Sem vantagem, dependência moderada | não | 37,44% | 0,20% | **0,21%** | até 3,49% | 1,91% |
| Z3: Sem vantagem, perdas agrupadas | não | 51,62% | 1,93% | **1,68%** | até 9,37% | 4,81% |
| Z4: Uma vitória de 2.000%, soma zero | não | 29,97% | 0,06% | **0,00%** | até 0,01% | 0,00% |
| Z5: Uma vitória de 6.000%, motor perde 2% | não | 53,04% | 14,13% | **0,00%** | até 0,00% | 0,00% |
| Z6: Sem vantagem, criadores repetidos | não | 40,03% | 2,56% | **1,88%** | até 11,50% | 3,24% |
| Z7: Sem vantagem, 4% sem preço | não | 37,98% | 0,13% | **0,12%** | até 3,46% | 1,80% |
| Z8: Vantagem que acaba na metade | não | 94,18% | 0,05% | **0,00%** | até 1,96% | 0,11% |
| Z9: Tudo junto, soma zero | não | 49,74% | 3,93% | **2,99%** | até 13,12% | 5,20% |
| N1: Empata antes dos custos | não | 13,22% | 0,00% | **0,00%** | até 0,00% | 0,00% |
| V5: Vantagem de 5% | sim | 72,22% | 15,22% | **15,06%** | até 55,96% | 40,97% |
| V7: Vantagem de 7,5% | sim | 88,25% | 48,08% | **47,96%** | até 86,77% | 75,50% |
| V10: Vantagem de 10% | sim | 97,37% | 82,51% | **82,56%** | até 98,36% | 94,21% |
| V15: Vantagem de 15% | sim | 100,00% | 99,86% | **99,87%** | até 100,00% | 99,97% |
| G10: Vantagem de 10%, perdas agrupadas | sim | 93,94% | 69,81% | **63,72%** | até 87,71% | 70,27% |

"Limite" é a parte das janelas em que o limite inferior do retorno fica acima de zero. Na versão 1 ele era o pior entre contrato e dia; a coluna traz o menor dos dois, que é o máximo que ele podia aprovar.

- **O gerador em C# reproduz o laboratório.** Parar todo dia no mundo Z2 dá 37,44% aqui e 37,33% lá. O roteiro no fim dá 0,20% e 0,15% no Z2, 1,93% e 1,78% no Z3, 14,13% e 13,2% no Z5, e 3,93% e 3,86% no Z9.
- **O limite inferior da versão 1 errava mais que o prometido.** Ele prometia 2,5%. Chegava a 9,4% com perdas agrupadas, 11,5% com criadores repetidos e 13,1% com tudo junto. Agora são 4,8%, 3,2% e 5,2%. Ainda fica acima do prometido nesses três mundos, então ele não substitui os outros critérios.
- **A aprovação final quase não mudou**, porque o PF acima de 1,5 já segurava quase tudo. O ganho está em não depender só dele.
- **Tentar de novo:** no pior mundo (Z9), a aprovação por engano cai de 3,0% na primeira janela para 1,4% na segunda e na terceira, 0,7% na quinta e 0,2% na décima (3.000 janelas cada). Somar dez dá perto de 10%, por estimativa. O laboratório, sem essa correção, chega a 27,5%. O teto de 5% prometido para todas as tentativas só vale sem dependência forte.

### Critério por critério

| Ponto do laboratório | Na central | Conclusão |
|---|---|---|
| Parar quando parece bom aprova 37,3% sem vantagem | Fim fixado no registro e parcial oculto | **Confirmado** o risco. Já estava coberto |
| Uma vitória de 6.000% passa 13,2% no roteiro | O limite inferior por contrato barra todas | **Refutado** para a central. Exigir lucro "sem as cinco melhores" não reduziria o erro medido e não foi acrescentado |
| Blocos de 7 dias com t de Student | Só contrato e dia | **Confirmado.** Corrigido com grupos de 7 dias. São blocos fixos, sem sorteio, para a mesma amostra dar sempre a mesma resposta |
| Criadores repetidos: 500 operações podem valer 116 | Não havia | **Confirmado.** O criador passou a ser gravado na compra, e a margem também é calculada por ele |
| Intervalo que inclui zero é inconclusivo | Aparecia como "Não atende" | **Confirmado.** Agora é "Insuficiente". Só reprova quando o intervalo inteiro é negativo |
| Mais de 5% sem desfecho é inconclusivo | Contava tudo como perda e concluía | **Confirmado.** Acrescentado o limite de 5% |
| Custos ausentes tornam a conta inconclusiva | Até 10% das operações sumiam da soma | **Confirmado.** Agora entram como perda total |
| Duas versões somadas são inconclusivas | As de outra coorte ficavam de fora, sem aviso | **Confirmado.** Uma operação de outra coorte já impede a aprovação |
| Trava de queda de 15% interrompe a coorte | O tempo parado contava como agente ligado | **Confirmado no código:** sem posições, a carteira fica parada até alguém mudar o limite. Esse tempo deixou de contar. A trava não mudou |
| Custos 1,5 vez maiores | Rede cheia e uma tentativa perdida por ordem | **Mantido.** O roteiro não define o multiplicador. Aqui o custo pior é calculado por operação, não por um fator |
| Queda sobre o pico, com US$ 300 | Queda sobre o capital inicial da carteira | **Mantido.** É igual ou mais severo depois de um lucro |
| Resultado positivo nos últimos 30% | Segunda metade do período | **Mantido.** O laboratório mediu 30% e 50% e não achou diferença |
| Aberta há menos de 2 h fica fora do corte | A central espera o desfecho por até 7 dias | **Mantido.** Nenhuma operação fica de fora |
| Venda parcial recebida conta, só o resto é perda | Perda do valor inteiro | **Mantido.** É mais severo e só vale para posição sem desfecho |
| Três perdas seguidas param o dia | Não aparecia no registro | O registro agora informa quantos contratos por dia a janela pede. No cálculo do laboratório, o ritmo do replay de junho levaria pelo menos 85 dias para 500 operações |

**Achado próprio, fora do laboratório:** a versão 1 datava todas as perdas assumidas no último dia. Com 4% sem desfecho, isso criava uma queda acima de 20% que nunca existiu, e só 0,7% das janelas passava nesse critério. A perda agora é datada quando o dinheiro saiu.

### Os 25 casos do verificador

Todos os aplicáveis foram refeitos no grupo `p1.1 prontidao validador`, e nenhum caso inconclusivo aprova.

- **Três não se aplicam ao juiz:** início fora da meia-noite (a janela começa no instante do registro), redes misturadas (o agente só simula na BNB Chain, e o registro recusa as outras) e segunda avaliação com outros dados (a primeira resposta é gravada e não é refeita, com teste próprio).
- **Alguns saem como "Bloqueado", e não como inconclusivos**, porque um critério do projeto foi reprovado de fato: livro que não fecha, venda repetida, a grande vitória de sorte, o lucro sem vantagem e a vantagem real de 5% que não alcança o PF de 1,5. A evidência do PF agora diz que reprovar não prova falta de vantagem.

### Potência

Uma estratégia com vantagem real pequena quase sempre termina sem aprovação. Passam 15% das que ganham 5% por operação, 48% das que ganham 7,5%, 83% das que ganham 10% e quase todas as que ganham 15%. São os mesmos números do laboratório, e quem barra é o PF de 1,5. As correções custaram pouco com 5% de vantagem (de 15,4% para 15,1%) e mais com 10% e perdas agrupadas (de 67,1% para 63,7%). Baixar a exigência aumentaria o erro, e não foi feito.

### Laboratório 47

Nada dele entrou no código. O que serve à prontidão já existe aqui: contagem seguida e acumulada separadas, ausência tratada como falta de cobertura e salto de relógio que não vira tempo. Os avisos no celular, o observador em outra máquina e o resumo com lista fechada de campos ficam como trabalho futuro, para o roteiro (D5).

## 9. Decisões que dependem do Kauan

1. Aprovar ou ajustar os limites marcados como proposta, agora com os quatro do laboratório 45.
2. Escolher quando registrar a primeira janela, e em qual carteira. O melhor momento é depois que as frentes A a D estiverem instaladas, porque mudar de versão com outra coorte interrompe a cobertura.
3. Escolher a duração. Recomendo 90 dias: 60 dias pedem nove contratos novos por dia, e 90 pedem seis.
