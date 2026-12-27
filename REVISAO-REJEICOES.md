# Qualidade das rejeições no Shadow

Seção 9 e a parte do Shadow e da observabilidade da Frente B da auditoria de 27/12/2026. PR independente, aberto sobre o PR 15 (`claude/integracao-522-524`). Nada foi publicado, e nenhuma regra de compra, saída, risco, perfil ou segurança mudou.

Fonte: diagnóstico da build 521, sessão `20261227-032143-9ab32790`, a partir de 03:22:28 UTC. A validação de 72 horas da 521 não terminou, então isto não é uma conclusão sobre ela. O repositório é público, por isso os dados brutos não estão aqui.

## 1. Conclusão

- **Os contadores 240 e 11/10 não falam do mesmo conjunto.** 240 são todos os estudos iniciados na sessão. 11 e 10 contam só os 48 estudos ainda abertos no momento da exportação. Nos 240, 92 tinham custos conhecidos no início e 68 tiveram resultado líquido em algum horizonte.
- **Nenhum dos 623 contratos classificados foi uma oportunidade potencialmente executável** pelas regras deste relatório. Onze ficaram como oportunidade hipotética.
- **O destino mais comum foi o pool esvaziado**: 114 dos 160 contratos com estudo completo, com mediana de 7,3 minutos.
- **O Shadow tinha uma lacuna que melhorava a aparência dos rejeitados.** Perdas quase totais saíam das medianas como "extremo não validado" ou "sem cotação".
- Os limites da classificação foram escritos depois de ver este diagnóstico. O resultado é exploratório e precisa ser repetido em uma sessão nova.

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

Um resultado por contrato. Repetições não somam: 25 ficaram de fora. Também ficaram fora 159 estudos ou acompanhamentos sem duas horas de registro e 8 casos de contratos que a carteira já havia operado.

| Categoria | Estudo completo | Sem vaga | Total |
|---|---:|---:|---:|
| Rejeição correta | 115 | 349 | 464 |
| Risco de segurança | 35 | 66 | 101 |
| Oportunidade hipotética | 3 | 8 | 11 |
| Oportunidade potencialmente executável | 0 | 0 | 0 |
| Movimento extremo não confirmado | 1 | 3 | 4 |
| Resultado inconclusivo | 1 | 29 | 30 |
| Dados incompletos | 5 | 8 | 13 |
| **Total** | **160** | **463** | **623** |

**Sem acompanhamento por falta de capacidade:** na 521, 575 contratos não tiveram estudo completo. Destes, 463 puderam ser reconstruídos com as cotações dos registros e estão na coluna "Sem vaga"; os demais não tinham duas horas de registro ou já haviam sido operados. Essa coluna é mais fraca: 203 das rejeições corretas dela são parciais, com intervalos sem preço.

| Motivo da rejeição | Contratos | Correta | Segurança | Hipotética | Executável | Extremo | Inconclusivo | Incompletos |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Filtro estratégico | 306 | 244 | 26 | 2 | 0 | 2 | 22 | 10 |
| Dados pendentes | 309 | 218 | 72 | 8 | 0 | 2 | 6 | 3 |
| Risco | 11 | 5 | 3 | 1 | 0 | 0 | 2 | 0 |

A soma por motivo é 626, e não 623, porque três contratos foram rejeitados por mais de um motivo em momentos diferentes.

### Como cada categoria é decidida

O alvo e o stop são os do próprio estudo, sobre o preço líquido de taxas, impostos, gas e impacto. Só entram cotações posteriores à rejeição.

1. **Risco de segurança:** havia alerta crítico, ou o alvo só apareceu antes de o pool ser esvaziado.
2. **Rejeição correta:** o stop veio antes do alvo, o pool foi esvaziado sem alvo observado, ou o preço terminou sem ganho. Com imposto desconhecido, a conta usa imposto zero, que é o melhor caso: se nem assim houve ganho, a rejeição vale.
3. **Oportunidade hipotética:** houve ganho líquido estimado, mas faltou alguma condição do item 4.
4. **Potencialmente executável:** segurança aprovada na hora da rejeição, motivo de filtro estratégico, impostos já conhecidos, alvo em duas cotações diferentes com pelo menos 10 s entre elas, nenhum intervalo sem preço antes disso, estudo completo e pool ainda ativo. Mesmo assim não prova que a ordem seria executada.
5. **Movimento extremo não confirmado:** variação acima de +900% ou queda de 99% sem que a liquidez explique.
6. **Inconclusivo:** um intervalo de mais de 90 s sem preço pode esconder o alvo ou o stop.
7. **Dados incompletos:** sem cotação ou sem imposto para concluir.

"Pool esvaziado" é liquidez de até 1% da inicial, repetida em três leituras por 60 s, ou confirmada no fim do estudo ou pela ausência do par. O PR 17 usa outro corte, menos de 10% em duas leituras com 25 s entre elas. Os números de esvaziamento dos dois PRs não são comparáveis diretamente.

### Exemplo de por que uma alta não é falha do agente

量子狗 (`0xfdc360…`) mostrava +708% líquidos hipotéticos aos 30 minutos e +2.510% aos 120. A segurança não estava aprovada na rejeição, e a variação passou do limite aceito aos 34 minutos. Fica como movimento extremo não confirmado, não como lucro perdido.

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
- **Evidência:** 8 casos, entre eles GMC (`0xdbef02…`), estudado às 03:43:18 UTC com a posição aberta.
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
- **Windows, rodada final:** o resultado está na verificação do PR 18.

## 7. Limitações restantes

- Uma única sessão de cerca de 9 horas, com regras escritas depois de ver os dados.
- "Potencialmente executável" igual a zero depende dessas regras e da falta de dados de segurança em muitos contratos. Não prova que nenhuma oportunidade existiu.
- A coluna "Sem vaga" foi reconstruída dos registros. Não é o que o acompanhamento leve teria medido.
- Sem teste com APIs ao vivo nem no computador do Kauan.
- As consultas extras usam o mesmo limite gratuito da DEX Screener e precisam ser observadas na próxima sessão.
