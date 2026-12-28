# Qualidade das rejeições no Shadow

Seção 9 e a parte do Shadow e da observabilidade da Frente B da auditoria de 27/12/2026. PR independente, aberto sobre o PR 15 (`claude/integracao-522-524`). Nada foi publicado, e nenhuma regra de compra, saída, risco, perfil ou segurança mudou.

Fontes: dois diagnósticos da mesma sessão da build 521. As seções 2 e 4 usam o primeiro e a seção 3 usa o segundo, mais novo. A validação de 72 horas da 521 não terminou, então isto não é uma conclusão sobre ela. O repositório é público, por isso os dados brutos, a identificação da sessão e os dados das operações não estão aqui. A versão completa fica nos arquivos do projeto.

> As regras agora são a R3: mesmas decisões, nomes novos e medidas adicionais. "Oportunidade hipotética" passou a se chamar "Oportunidade perdida". Ver [REVISAO-EVOLUCAO.md](REVISAO-EVOLUCAO.md).

## 1. Conclusão

- **Os contadores 240 e 11/10 não falam do mesmo conjunto.** 240 são todos os estudos iniciados na sessão. 11 e 10 contam só os 48 estudos ainda abertos no momento da exportação. Nos 240, 92 tinham custos conhecidos no início e 68 tiveram resultado líquido em algum horizonte.
- **Nenhum dos 723 pools classificados foi uma oportunidade potencialmente executável** pelas regras deste relatório. Treze ficaram como oportunidade hipotética.
- **286 rejeições foram corretas com cobertura completa e 250 foram provavelmente corretas, com cobertura parcial.** Não são uma taxa de precisão: a amostra não é aleatória, os pools de mesmo nome não são independentes e parte da classificação foi reconstruída dos registros.
- **O destino mais comum foi o pool esvaziado**: 115 dos 161 pools com estudo completo, com mediana de 7,3 minutos.
- **O Shadow tinha uma lacuna que melhorava a aparência dos rejeitados.** Perdas quase totais saíam das medianas como "extremo não validado" ou "sem cotação".
- Os limites da classificação foram escritos depois de ver o primeiro diagnóstico. O resultado é exploratório e precisa ser repetido em uma sessão nova.

## 1.1 Auditoria do ChatGPT: os quatro pontos

As regras passaram da versão R1 para a R2. Registros das duas versões não se somam.

| Ponto | Estado | Causa raiz | Correção | Teste |
|---|---|---|---|---|
| 1. Confirmação após lacuna | Confirmado | A sequência de confirmação só recomeçava quando o preço caía abaixo do alvo, e a lacuna só era conferida antes do alvo | Mais de 90 s sem preço, ou com a mesma cotação repetida, recomeça a sequência. Se isso ocorre entre o alvo e a confirmação, o caso não pode ser executável | `rejeicoes auditoria do PR 18` |
| 2. Extremo negativo | Confirmado | Alta e queda usavam o mesmo horário | Horários separados. Só a alta conta como alta anterior ao esvaziamento | `rejeicoes auditoria do PR 18` |
| 3. Informação futura | Possibilidade confirmada, sem ocorrência na sessão | A busca aceitava 5 s depois do início e, sem opção, a primeira decisão | Só vale a última decisão escrita até o início do estudo, com no máximo 330 s. Sem ela, o estado é "desconhecida" e o caso não pode ser executável | `rejeicoes sem informacao futura` |
| 4. Cobertura parcial | Confirmado | A parcela parcial aparecia só no arquivo, não como categoria | Nova categoria "Rejeição provavelmente correta" na tela, nos relatórios e no ZIP | `rejeicoes auditoria do PR 18`, `rejeicoes registro e resumo` |

**Evidência antes da correção,** com dados fictícios no código antigo: alvo aos 10 minutos seguido de cinco minutos sem dados saía como "Potencialmente executável". Uma queda de 99,5% seguida de esvaziamento saía como "Risco de segurança, alta vista em 20m".

**Defeito vizinho encontrado:** uma queda até o stop entre o alvo e a confirmação também permitia "Potencialmente executável". Foi corrigido e tem teste.

**Impacto na sessão:** no primeiro diagnóstico, 203 pools passaram de "correta" para "provavelmente correta", e um passou de "Risco de segurança" para "Rejeição correta" pelo ponto 2. Os pontos 1 e 3 não mudaram nenhum resultado. Todos os 244 estudos do diagnóstico atualizado têm decisão anterior, com no máximo 300 s. Nenhuma decisão de compra ou venda muda.

**Também mudou no ponto 3:** o valor, os custos e os limites usados para os pools sem vaga vêm de um estudo com a mesma configuração registrada, e não do primeiro estudo da sessão. A sessão teve uma só configuração, então os números não mudaram.

**Limitações restantes:** 90 s sem preço continua sendo um limite escolhido, e quedas mais curtas entre duas leituras não são vistas. O texto "desconhecida" só existe na leitura de registros antigos, porque o programa conhece o estado na hora da rejeição.

### O que está sendo contado

- **Contrato:** o endereço do token. **Pool:** contrato mais par de negociação. A classificação conta pools. Nesta sessão os 723 pools são de 723 contratos.
- **Estudo:** um acompanhamento de duas horas. O mesmo pool pode ter vários, e só o primeiro completo conta.
- **Tentativa:** cada vez que um pool rejeitado pediu vaga. Não é estudo nem oportunidade.
- **Oportunidade:** só as categorias "hipotética" e "potencialmente executável". Nenhuma prova que a ordem seria executada.

## 2. O que cada contador significa

| Contador | Significado confirmado | O que não significa |
|---|---|---|
| 699 contratos sem vaga | Pares distintos de contrato e pool que tiveram a vaga recusada ao menos uma vez na sessão | Não são 699 contratos que nunca foram estudados |
| 12.179 tentativas | Quantas vezes a vaga foi recusada; o mesmo contrato repete a cada avaliação | Não são contratos |
| 240 estudos iniciados | Estudos abertos na sessão, de 193 contratos distintos (47 repetições) | Não inclui os 49 herdados |
| 11 simuláveis | Dos 48 estudos abertos na exportação, quantos tinham custos conhecidos | Não é 11 de 240 |
| 10 com saída | Dos mesmos 48, quantos tinham saída estimada | Não é venda executada |

Pelos registros de decisão, 766 contratos passaram pela regra da amostra, 191 receberam estudo novo e 575 nunca tiveram estudo completo. Por essa conta, perto de 124 dos 699 foram estudados em outro momento. É uma estimativa, porque os registros não guardam todas as avaliações.

## 3. Classificação dos rejeitados

Diagnóstico atualizado, com as regras R2. Um resultado por pool. Ficaram de fora 25 repetições, 149 estudos ou acompanhamentos sem duas horas de registro e 10 casos de contratos que a carteira já havia operado.

| Categoria | Estudo completo | Sem vaga | Total |
|---|---:|---:|---:|
| Rejeição correta, cobertura completa | 117 | 169 | 286 |
| Rejeição provavelmente correta, cobertura parcial | 0 | 250 | 250 |
| Risco de segurança | 34 | 86 | 120 |
| Oportunidade hipotética | 3 | 10 | 13 |
| Oportunidade potencialmente executável | 0 | 0 | 0 |
| Movimento extremo não confirmado | 1 | 4 | 5 |
| Resultado inconclusivo | 1 | 33 | 34 |
| Dados incompletos | 5 | 10 | 15 |
| **Total** | **161** | **562** | **723** |

A coluna "Sem vaga" foi reconstruída com as cotações dos registros e é mais fraca do que a de estudo completo.

**Parte que as regras não tinham visto:** 98 pools terminaram depois do fim do primeiro diagnóstico, 97 deles sem vaga. Foram 24 corretas, 45 provavelmente corretas, 20 riscos de segurança, 2 hipotéticas, 1 extremo, 4 inconclusivas e 2 com dados incompletos. Nenhuma foi potencialmente executável. É a mesma sessão e o mesmo mercado, então ajuda pouco como validação.

**Sem cobertura:** a 521 não tinha acompanhamento leve, então todos os pools da coluna "Sem vaga" ficaram sem estudo na hora. A partir deste PR, quem não cabe nem no acompanhamento leve aparece em "Sem acompanhamento por falta de vaga".

| Motivo da rejeição | Pools | Correta | Prov. correta | Segurança | Hipotética | Executável | Extremo | Inconclusivo | Incompletos |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Dados pendentes | 365 | 143 | 114 | 85 | 9 | 0 | 2 | 8 | 4 |
| Filtro estratégico | 348 | 143 | 134 | 30 | 3 | 0 | 3 | 24 | 11 |
| Risco | 13 | 3 | 2 | 5 | 1 | 0 | 0 | 2 | 0 |

A soma por motivo é 726, e não 723, porque três pools foram estudados por mais de um motivo em momentos diferentes.

### Como cada categoria é decidida

O alvo e o stop são os do próprio estudo, sobre o preço líquido de taxas, impostos, gas e impacto. Só entram cotações posteriores à rejeição.

1. **Risco de segurança:** havia alerta crítico, ou o alvo só apareceu antes de o pool ser esvaziado.
2. **Rejeição correta:** com o preço acompanhado sem intervalos até o desfecho, o stop veio antes do alvo, o pool foi esvaziado sem alvo observado, ou o preço terminou sem ganho. Com imposto desconhecido, a conta usa imposto zero, que é o melhor caso: se nem assim houve ganho, a rejeição vale. Quando o pool foi esvaziado sem alvo observado, mas houve intervalo sem preço antes, a categoria é **provavelmente correta**.
3. **Oportunidade hipotética:** houve ganho líquido estimado, mas faltou alguma condição do item 4.
4. **Potencialmente executável:** segurança aprovada na hora da rejeição, motivo de filtro estratégico, impostos já conhecidos, alvo em duas cotações diferentes com pelo menos 10 s entre elas, nenhum intervalo sem preço nem stop antes da confirmação, estudo completo e pool ainda ativo. Mesmo assim não prova que a ordem seria executada.
5. **Movimento extremo não confirmado:** variação acima de +900% ou queda de 99% sem que a liquidez explique.
6. **Inconclusivo:** um intervalo de mais de 90 s sem preço pode esconder o alvo ou o stop.
7. **Dados incompletos:** sem cotação ou sem imposto para concluir.

"Pool esvaziado" é liquidez de até 1% da inicial, repetida em três leituras por 60 s, ou confirmada no fim do estudo ou pela ausência do par. O PR 17 usa outro corte, menos de 10% em duas leituras com 25 s entre elas. Os números de esvaziamento dos dois PRs não são comparáveis diretamente.

### Exemplo de por que uma alta não é falha do agente

Um contrato rejeitado mostrava +708% líquidos hipotéticos aos 30 minutos e +2.510% aos 120. A segurança não estava aprovada na rejeição, e a variação passou do limite aceito aos 34 minutos. Fica como movimento extremo não confirmado, não como lucro perdido.

## 4. Achados

### 4.1 Contadores com nomes que confundiam conjuntos diferentes
- **Estado:** confirmado.
- **Evidência:** seção 2. O rótulo "únicos, fora do estudo" sugeria contratos nunca estudados.
- **Causa raiz:** a tela e o registro usavam o mesmo nome para o total da sessão e para os estudos abertos.
- **Impacto nas operações:** nenhum nas compras; leva a conclusões erradas sobre a amostra.
- **Correção:** rótulos corrigidos, denominador na tela ("33 de 48"), repetições em separado e novo evento `shadow_cobertura`.
- **Teste:** `rejeicoes vagas e cobertura`.
- **Limitação:** arquivos da 521 mantêm os nomes antigos.

### 4.2 Perdas quase totais fora das medianas
- **Estado:** confirmado, também encontrado de forma separada no PR 17.
- **Evidência:** os 63 casos "Extremo bruto nao validado" aos 30 minutos eram quedas de 99,9% com liquidez perto de zero. Os 40 "Sem cotacao na janela" tinham a última liquidez abaixo de 10% da inicial.
- **Causa raiz:** a proteção contra preço falso não olhava a liquidez, então tratava pool vazio como preço suspeito.
- **Impacto nas operações:** nenhum nas compras; as medianas dos rejeitados pareciam melhores do que a realidade.
- **Correção:** o pool esvaziado é identificado, contado e entra na classificação. As medianas antigas não foram recalculadas; o relatório automático traz a coluna "Pool esvaziado" e o aviso de que a mediana os deixa de fora.
- **Teste:** `rejeicoes pool vazio`.
- **Limitação:** não distingue retirada de liquidez de migração do pool para outro par.

### 4.3 Vagas presas em pools mortos
- **Estado:** confirmado.
- **Evidência:** de 414 vagas-hora, 227 (55%) foram gastas em pools já abaixo de 10% da liquidez inicial.
- **Causa raiz:** o estudo guardava a vaga por cerca de 125 minutos, mesmo com o pool vazio.
- **Impacto nas operações:** nenhum nas compras; menos contratos estudados.
- **Correção:** o pool esvaziado libera a vaga e continua a ser medido nos horizontes.
- **Teste:** `rejeicoes vagas e cobertura`.
- **Limitação:** o ganho real de vagas só aparece em uma sessão nova.

### 4.4 Contratos rejeitados sem acompanhamento
- **Estado:** confirmado.
- **Evidência:** 575 contratos sem estudo completo.
- **Causa raiz:** 60 vagas, das quais 48 comuns, para 766 contratos elegíveis.
- **Impacto nas operações:** nenhum nas compras; a qualidade das rejeições era desconhecida para a maioria.
- **Correção:** acompanhamento leve de até 300 contratos, lidos só perto de 5, 15, 30, 60 e 120 minutos, com no máximo uma consulta de 30 endereços a cada 15 s na mesma API gratuita. Quem não cabe nem ali é contado como sem acompanhamento.
- **Teste:** `rejeicoes sem vaga`.
- **Limitação:** entre dois horizontes há intervalos sem preço, então a maioria dos ganhos vistos ali só pode ser hipotética ou inconclusiva.

### 4.5 Viés de seleção
- **Estado:** confirmado, de tamanho moderado.
- **Evidência:** medianas na primeira avaliação elegível, estudados contra nunca estudados: pontuação 45 e 39, volume de 5 minutos US$ 1.189 e US$ 753, liquidez US$ 22.667 e US$ 20.450, valor de mercado US$ 14.947 e US$ 11.468, imposto conhecido 52% e 47,5%.
- **Causa raiz:** as vagas vão para quem é avaliado quando há espaço, o que favorece tokens mais ativos. A amostra também exclui de propósito curvas da Four.meme (978 dos 1.929 contratos), pools sem liquidez e pontuação abaixo de 20.
- **Impacto nas operações:** nenhum nas compras; o resultado dos estudados não vale para todos os rejeitados.
- **Correção:** o acompanhamento leve reduz a diferença, e cada resultado mostra de qual grupo veio.
- **Teste:** `rejeicoes sem vaga`, `rejeicoes registro e resumo`.
- **Limitação:** curvas da Four.meme continuam fora.

### 4.6 Duplicações
- **Estado:** confirmado.
- **Evidência:** 47 dos 240 estudos repetiam contrato. Além disso, os 623 contratos têm só 363 nomes; BUNNI aparece em 36 contratos.
- **Causa raiz:** um contrato pode ser estudado de novo depois de um estudo encerrado, o que é intencional.
- **Impacto nas operações:** nenhum nas compras; somar estudos dá peso extra aos contratos repetidos.
- **Correção:** o resumo conta um resultado por contrato e mostra as repetições. Tokens de mesmo nome contam separados.
- **Teste:** `rejeicoes registro e resumo`.
- **Limitação:** contratos de mesmo nome podem ter a mesma origem, então não são casos independentes.

### 4.7 Custos desconhecidos no início
- **Estado:** confirmado.
- **Evidência:** 148 dos 240 começaram sem custo completo. Seis souberam depois, um recebeu alerta depois e 141 nunca souberam.
- **Causa raiz:** as fontes de auditoria não haviam respondido para o contrato.
- **Impacto nas operações:** a compra continua bloqueada nesses casos, como deve ser.
- **Correção:** nenhum valor é inventado. O imposto zero só serve para confirmar rejeições, nunca para apontar oportunidades.
- **Teste:** `rejeicoes classificacao`.
- **Limitação:** nenhum desses casos pode chegar a "potencialmente executável".

### 4.8 Contratos comprados estudados como rejeitados
- **Estado:** confirmado.
- **Evidência:** 8 casos, um deles iniciado com a posição ainda aberta.
- **Causa raiz:** com posição aberta, a avaliação recusa nova compra, e o Shadow lia isso como rejeição.
- **Impacto nas operações:** nenhum; contaminava a amostra.
- **Correção:** contratos já operados pela carteira não abrem estudo de rejeição.
- **Teste:** `rejeicoes vagas e cobertura`. O teste `522 revisao acompanhamento` passou a criar o estudo antes da posição, porque a ordem anterior dependia deste defeito.
- **Limitação:** estudos antigos gravados pela 521 não são apagados.

### 4.9 Falha de consulta lida como par inexistente
- **Estado:** confirmado no código; não foi medido quantas vezes ocorreu na 521.
- **Causa raiz:** um lote sem resposta da DEX Screener era tratado como lote que respondeu sem o par.
- **Impacto nas operações:** nenhum nas compras; podia encerrar um acompanhamento por engano.
- **Correção:** só uma resposta válida conta como ausência.
- **Teste:** `rejeicoes pool vazio`.
- **Limitação:** não foi testado com a API real.

## 5. O que fica disponível

- Tabela "Qualidade da rejeição" em Laboratório, Oportunidades rejeitadas.
- `rejeicoes.csv`, `rejeicoes_resumo.csv` e `shadow_cobertura.csv` no ZIP de diagnóstico, e uma seção nos relatórios automáticos. O envio externo continua desligado por padrão.
- `Testes.exe --rejeicoes <pasta da sessão> <saida.csv> [início UTC]`, que aplica as mesmas regras a registros antigos.

## 6. Testes

- **Linux (mono):** grupos `rejeicoes`, `522`, `524` e `interface` sem falhas depois da última mudança em cada parte.
- **Decisões:** `--decisoes` comparado com o PR 15 (98faac7) em 12.000 tokens fictícios e 4 carteiras: 84.076 linhas e 1.954 operações idênticas.
- **Linux, suíte completa** em um só processo, já com as correções do PR 15 até 98faac7: 294.375 verificações, nenhuma falha. A gravação de MP4 só é testada no Windows.
- **Windows, primeira rodada:** 294.265 verificações e um grupo com falha, `rejeicoes sem vaga`. O teste pedia 22 endereços de uma vez ao servidor local simulado, e o Windows recusa endereços com mais de 260 caracteres entre barras nesse servidor. O teste passou a usar cinco. O programa não mudou por isso.
- **Windows, segunda rodada:** os cinco grupos `rejeicoes` passaram. Falhou `524 revisao estudos sociais`, um teste do PR 15 com a mesma causa, já corrigido lá (df42f7b) e trazido para cá.
- **Windows, terceira rodada (e4d5bab):** 294.399 verificações, nenhuma falha.
- **Depois das correções da auditoria (R2), Windows (006b09d):** 294.422 verificações, nenhuma falha.
- **Com a base mais nova do PR 15 (7452ec4), Linux:** 294.491 verificações, nenhuma falha, e decisões idênticas. O resultado do Windows está na verificação do PR 18.

## 7. Limitações restantes

- Uma única sessão de cerca de 10 horas, com regras escritas depois de ver os dados.
- "Potencialmente executável" igual a zero depende dessas regras e da falta de dados de segurança em muitos contratos. Não prova que nenhuma oportunidade existiu.
- A coluna "Sem vaga" foi reconstruída dos registros. Não é o que o acompanhamento leve teria medido.
- Sem teste com APIs ao vivo nem no computador do Kauan.
- As consultas extras usam o mesmo limite gratuito da DEX Screener e precisam ser observadas na próxima sessão.
