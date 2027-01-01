# P2, frente E: controle da Ethereum, hipóteses e tamanhos em Shadow

01/01/2027. Base: a branch da P2 (PR 66). Sem merge, publicação, instalação nem número de build. Os testes usam só dados fictícios. A rodada com dados reais está na seção 9.

## 0. O que o documento definitivo pediu

| Pedido | Onde está | Teste | O que falta |
|---|---|---|---|
| Controle da Ethereum com US$ 5 sobre US$ 300, exposição de US$ 15 e perda diária de US$ 10 | `src/295`, `src/296`, `src/297`, aba **Controle** | `p2 controle`, 7 grupos | Amostra real |
| Mesmos candidatos, desde antes do filtro de custo, com a informação do mesmo instante | `TwinDesk.Hear`, que recebe a avaliação do ciclo | `mesmos candidatos` | Nada |
| Rota, gas, taxas, impacto e decisão para cada tamanho | `TwinMath.Weigh` | `mesmos candidatos`, `igual ao ciclo` | Rota alternativa: as duas usam o mesmo pool |
| Casos aceitos só em um cenário, recusas e motivos | `casos.ndjson` e a aba | `mesmos candidatos`, `janela` | Nada |
| Livros, coortes e relatórios separados, fora do consolidado | pasta `estudos-cadeia/controle-ethereum`, coorte `shadow-…` | `separado` | Nada |
| Não envia ordens, não duplica amostras, não gasta a reserva das saídas | o controle não publica operações nem faz consulta própria | `separado` | Nada |
| Retorno, exposição, custos, frequência e drawdown | `TwinText` | `medidas` | Amostra real |
| Hipóteses sobre permanência, liquidez, realização parcial e vencedoras | `src/290`, `src/291` | `p2 hipoteses saidas` | Amostra real |
| Desenvolvimento, validação e teste em ordem no tempo | `IdeaMaker.Split` e o teste com contratos novos | `p2 hipoteses periodos` | Nada |
| Nenhuma regra promovida sozinha | não existe código que aplique | `p2 hipoteses fora do motor` | Nada |
| Estudo de US$ 5, 10, 25, 50, 100, 250 e 500 | `src/298`, `src/299`, aba **Tamanhos** | `p2 tamanhos`, 4 grupos | Amostra real |
| PR 63 dentro do PR 66 | comparação dos arquivos no 9a8ad76 | diferença de um texto só, mudado na integração | Nada |

## 1. Hipóteses: o que existe agora

Uma aba **Hipóteses** na tela Redes. O programa examina as operações e as recusas já encerradas de cada rede, escreve hipóteses de melhoria e testa cada uma ao lado das regras em vigor, só com oportunidades que começam depois.

**Nada muda sozinho.** Não há botão nem código que aplique uma hipótese. Um resultado bom só pede uma decisão do Kauan, e usá-lo abriria outra coorte. Um teste lê o código e confere que nenhum outro arquivo usa as hipóteses e que elas não compram, não vendem, não mudam opções e não consultam a rede.

Vem desligado. Para funcionar, exige duas opções em Configurações: **Hipóteses de melhoria** e a análise pós-operação, que grava os dados.

## 2. O que pode ser testado

| Assunto | Perguntas |
|---|---|
| Saídas | Outro stop, alvo, trailing, parcela vendida no alvo ou prazo |
| Permanência | Sair mais cedo quando a posição não andou |
| Liquidez | Sair quando a liquidez cai em relação à compra ou ao maior valor visto |
| Vencedoras | Depois de um ganho, não deixar a posição voltar ao prejuízo, ou seguir o preço mais de perto |
| Entrada | Entrar na decisão, 30 s ou 120 s depois, com outro valor ou só com custo de ida e volta menor |
| Filtros | Exigir um mínimo ou um máximo de uma característica conhecida na decisão |
| Recusas | Aceitar quem foi recusado por um único motivo de mercado ou de custo |

As saídas de permanência, liquidez e vencedoras são acrescentadas às regras em uso. Elas só podem sair antes, nunca adiar uma saída que já existe.

**A segurança nunca é afrouxada:**

- Não existe pergunta que reduza a exigência sobre o contrato.
- Uma recusa só conta quando a auditoria tinha aprovado o contrato naquela hora. Sem auditoria, é desconhecido, e fica de fora.
- O mínimo de liquidez e as outras regras que `Rejections.Protects` já trata como proteção também ficam de fora, mesmo que os tokens recusados tenham subido.
- O que mede perigo (nota de risco, concentração, impostos, dados desconhecidos) só pode ficar mais exigente.
- Recusa por falta de vaga ou de saldo é limite de risco, e não vira pergunta.

## 3. Como uma hipótese é testada

1. **Desenvolvimento.** Os dois terços mais antigos das operações encerradas, com 30 contratos diferentes ou mais. Só eles escolhem a pergunta.
2. **Validação.** As operações seguintes, com 15 contratos ou mais. Quem ainda estava aberto na divisão fica de fora dos dois lados. Cada assunto leva uma pergunta só, a que foi melhor no desenvolvimento. Se ela falhar aqui, não vira hipótese, e a reprovação fica contada na tela.
3. **Teste.** 60 contratos novos, em 7 dias ou mais, cada contrato uma vez. O prazo é de 45 dias. A amostra fecha por quantidade, nunca por resultado, e o parcial fica oculto.
4. **Resposta, uma só vez.** Compara os pontos por oportunidade com os das regras em vigor. Para ser "melhor", o limite de baixo precisa ficar acima de zero, também com custos piores. Criadores e dias são tratados como grupos, porque tokens do mesmo criador não são provas separadas.
5. **Muitas tentativas.** Cada hipótese a mais de uma rede tem um erro aceito menor. Em cada rede, a soma fica abaixo de 5%, e a contagem não recomeça com outra coorte. As três redes juntas podem chegar a 15%.

São pelo menos 45 contratos em 5 dias para a primeira hipótese, e no máximo 3 em teste por rede. A validação pode ser consultada de novo quando chegam operações, então ela só filtra. Quem prova é o teste.

O registro só cresce, e cada linha leva a assinatura da anterior. Não há comando para apagar, estender ou encerrar uma hipótese. Se o arquivo for alterado, nada novo é escrito, e a tela avisa.

**Os limites acima são propostas.** Nenhum saiu de dados do projeto. Eles entram no selo de cada hipótese: se mudarem depois, ela termina como insuficiente.

## 4. Preços e dados ausentes

- A simulação usa a conta do agente de cada rede (`PaperMath` e `ExitRules` na BNB, `NetMath` em Solana e Ethereum), chamada e não copiada.
- Uma decisão só vê cotações que já tinham chegado. A compra de um token recusado usa a primeira cotação posterior à recusa, em até 90 s.
- Preço, imposto, custo ou profundidade desconhecidos deixam o caso sem resposta. Nunca viram zero.
- Um intervalo de mais de 120 s sem cotação encerra o caso. O que restava da posição conta como perda total para a hipótese, porque o token que some das cotações costuma ser o que perdeu a liquidez.
- Se mais de 20% dos casos ficarem sem resposta, ou se o Shadow ficar a mais de 5 pontos das operações simuladas, a hipótese não é julgada.

## 5. O que foi medido

Tudo com dados fictícios.

| Medida | Resultado |
|---|---|
| Decisões do agente contra a build 529 | 84.076 linhas idênticas (Linux) |
| Shadow contra o ciclo real de Solana e Ethereum | 24 operações, todas a menos de 0,5 ponto |
| Hipótese sem diferença real aprovada por acaso | 1,0% de 1.500, com erro aceito de 2,5% |
| Hipótese sem diferença real reprovada por acaso | 1,7% de 1.500 |
| Vantagem de 5 pontos por oportunidade reconhecida | 18% das vezes |
| Vantagem de 10 pontos | 64% |
| Vantagem de 15 pontos | 87% |
| Vantagem de 20 pontos | 98% |

As quatro últimas linhas valem para a primeira tentativa de uma rede. As seguintes têm erro aceito menor e reconhecem menos. **"Sem diferença provada" não quer dizer igual.**

## 6. Limites

- Nenhuma hipótese foi escrita com dado real. A primeira só pode aparecer depois de 45 contratos encerrados em uma rede.
- Um prazo maior que o atual não pode ser medido: as cotações seguidas acabam poucos minutos depois do prazo. Esse caso fica inconclusivo.
- Cada oportunidade é vista sozinha, sem o saldo e as vagas da carteira. Uma regra que segura posições por mais tempo ocuparia vagas, e isso não é descontado.
- A entrada adiada não refaz os filtros.
- O imposto de venda é o conhecido na decisão. Uma mudança posterior só aparece se virar alerta.
- O registro acompanha um número limitado de recusas ao mesmo tempo. As que ficam sem vaga não entram, e por isso as recusas são uma amostra por ordem de chegada.
- Na BNB, a comparação com as operações reais do agente só será medida com o registro em uso. Se a distância passar de 5 pontos, a hipótese termina sem julgamento.

## 7. Controle da Ethereum

O controle recebe a mesma avaliação que o ciclo operacional acabou de fazer, com a mesma cotação, o mesmo gas e o mesmo instante, e refaz a conta com US$ 5 sobre US$ 300. Ele usa as mesmas funções do ciclo (`NetMath`, `NetBook`, `NetRules`), com livro próprio.

- **Confere com o ciclo.** Em 5 caminhos de preço, o controle deu o mesmo resultado que um ciclo de US$ 5 rodando sozinho.
- **Não interfere.** A carteira operacional fica igual com e sem o controle, com o mesmo número de consultas.
- **Sem resposta.** Se o operacional desiste antes da confirmação, a auditoria daquele mercado não existe. O controle não compra e registra "sem resposta", porque auditar por conta própria gastaria consultas.
- **Sem segunda chance.** Depois que o operacional compra um ativo, o controle não volta a avaliá-lo.
- **Preço mais espaçado.** Depois que o operacional vende, o preço do controle vem do acompanhamento do scanner, a cada 60 s, ou 300 s em mercados vistos há mais de 2 h. O relatório conta esses intervalos. Eles podem piorar ou melhorar a saída do controle.
- **Mesmos filtros da operacional.** Os limites de liquidez e volume da Ethereum são proporcionais a US$ 25. Uma carteira só de US$ 5 poderia ver mercados menores, e o controle não os vê, porque a comparação é sobre os mesmos candidatos.
- **Casos.** Um mercado que volta depois de 10 minutos conta como outro caso.
- **Posição sem preço por 24 h** conta como perda total, e o relatório diz.

## 8. Estudo de tamanhos

**Custo.** Cada mercado que passou pelos filtros de mercado é pesado uma vez, na primeira avaliação com custo de rede medido, nos sete tamanhos e com a mesma cotação. Isso acontece antes do filtro de custo. Mercado com custo não lido espera; não vira zero.

**Resultado.** As operações encerradas da coorte são refeitas com cada tamanho, com as mesmas cotações e saídas.

Limites:

- O resultado dos tamanhos grandes é um teto. A conta supõe que a ordem não muda os preços que vieram depois.
- Na BNB Chain o custo só existe nas compras que o agente fez. Os mercados recusados não entram, e isso favorece tamanhos parecidos com o atual.
- Só entram mercados que passaram nos limites de liquidez e volume da rede. Na Ethereum eles são cinco vezes maiores, e isso favorece os tamanhos grandes.
- O imposto só é conhecido depois da auditoria. Antes disso ele fica desconhecido, e a tela não o soma.
- Com menos de 30 operações, a tela diz que são poucas.

Nenhum tamanho é recomendado e a entrada operacional não muda. Um teste confere.

## 9. Rodada com dados reais

50 minutos em 01/01/2027, no Linux, com as fontes reais, regras em uso e as três redes juntas, só em Paper Mode. Commit ae33930, **antes** de a integração mudar os limites da Ethereum e cobrar as ordens que falham. Os custos da Ethereum abaixo ficam, por isso, um pouco menores que os da versão atual. Nenhuma falha nos ciclos de Solana e Ethereum.

**Controle.** Dois mercados, em três casos. Os dois tamanhos passaram no custo e a segurança recusou os três contratos. Ninguém comprou. Ida e volta entre 4,1% e 5,8% com US$ 25, e entre 9,3% e 9,7% com US$ 5. Retorno, exposição e drawdown continuam sem amostra.

**Tamanhos.** Mediana da ida e volta, sem operações encerradas:

| Entrada | Solana, 4 mercados | Ethereum, 2 mercados |
|---|---|---|
| US$ 5 | 4,9% | 9,5% |
| US$ 10 | 4,9% | 6,3% |
| US$ 25 | 5,4% | 5,0% |
| US$ 50 | 6,3% | 5,3% |
| US$ 100 | 8,1% | 6,9% |
| US$ 250 | 13,2% | 11,9% |
| US$ 500 | 20,3% | 18,7% |

Com US$ 500, metade dos mercados seria recusada pelo custo. São seis mercados em uma hora de um dia: isso mostra que a medição funciona, e não qual tamanho usar. A BNB Chain não comprou nada, e a Solana abriu uma posição que ainda estava aberta no fim.

## 10. Achados

| Achado | Situação | Evidência e impacto | Mudança | Limite |
|---|---|---|---|---|
| O conteúdo do PR 63 está no PR 66 | Confirmado | Arquivos iguais no 9a8ad76, menos um texto | Nenhuma | |
| A validação usava o mesmo período que escolhia a pergunta | Confirmado | Não havia período de validação; uma pergunta ruim gastava uma vaga de teste | Três períodos, `p2 hipoteses periodos` | A validação pode ser consultada mais de uma vez |
| Um arquivo cortado no meio era lido como linha válida | Confirmado | O leitor do mono aceita JSON incompleto; no Windows não foi medido | Linha sem fechamento é descartada e contada, `p2 controle reabrir` | |
| US$ 25 sobre US$ 1.500 rende mais que US$ 5 sobre US$ 300 | Inconclusivo | Sem operações suficientes | Medição pronta | Depende de semanas de uso |
| Um tamanho maior melhora o resultado líquido | Inconclusivo | Só a conta de custo é certa: taxa fixa pesa nos pequenos e impacto nos grandes | Medição pronta | O resultado dos grandes é um teto |
| As saídas novas melhoram o resultado | Inconclusivo | Nenhuma foi medida com dado real | Medição pronta | Exige 45 contratos para perguntar e 60 para responder |

## 11. Arquivos, testes e espaço

| Parte | Arquivos | Testes | Limite em disco |
|---|---|---|---|
| Hipóteses | `src/290` a `src/294` | `tests/Hipoteses.cs`, 15 grupos | 50 MB |
| Controle | `src/295` a `src/297` | `tests/Controle.cs`, 7 grupos | 50 MB por arquivo, em três arquivos |
| Tamanhos | `src/298`, `src/299` | `tests/Tamanhos.cs`, 4 grupos | 50 MB |

Ao chegar no limite, cada parte para de gravar, avisa e não apaga nada.

Conferido no Linux. No ae33930, as decisões do agente são idênticas às da build 529 (84.076 linhas). Com a integração 9786dbe, os grupos `p2 controle`, `p2 tamanhos`, `p2 hipoteses` e `contratos` passam, com 2.319 verificações e nenhuma falha. A suíte do Windows roda no PR 66.
