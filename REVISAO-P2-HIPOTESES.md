# P2.1, frente E: hipóteses de melhoria em Shadow

31/12/2026. Base: a branch da P2 (frente A), com o registro de operações da frente D. Sem merge, publicação, instalação nem número de build. Só dados fictícios.

## 1. O que existe agora

Uma aba **Hipóteses** na tela Redes. O programa examina as operações e as recusas já encerradas de cada rede, escreve hipóteses de melhoria e testa cada uma ao lado das regras em vigor, só com oportunidades que começam depois.

**Nada muda sozinho.** Não há botão nem código que aplique uma hipótese. Um resultado bom só pede uma decisão do Kauan, e usá-lo abriria outra coorte. Um teste lê o código e confere que nenhum outro arquivo usa as hipóteses e que elas não compram, não vendem, não mudam opções e não consultam a rede.

Vem desligado. Para funcionar, exige duas opções em Configurações: **Hipóteses de melhoria** e a análise pós-operação, que grava os dados.

## 2. O que pode ser testado

| Assunto | Perguntas |
|---|---|
| Saídas | Outro stop, alvo, trailing, parcela vendida no alvo ou prazo |
| Entrada | Entrar na decisão, 30 s ou 120 s depois, com outro valor ou só com custo de ida e volta menor |
| Filtros | Exigir um mínimo ou um máximo de uma característica conhecida na decisão |
| Recusas | Aceitar quem foi recusado por um único motivo de mercado ou de custo |

**A segurança nunca é afrouxada:**

- Não existe pergunta que reduza a exigência sobre o contrato.
- Uma recusa só conta quando a auditoria tinha aprovado o contrato naquela hora. Sem auditoria, é desconhecido, e fica de fora.
- O mínimo de liquidez e as outras regras que `Rejections.Protects` já trata como proteção também ficam de fora, mesmo que os tokens recusados tenham subido.
- O que mede perigo (nota de risco, concentração, impostos, dados desconhecidos) só pode ficar mais exigente.
- Recusa por falta de vaga ou de saldo é limite de risco, e não vira pergunta.

## 3. Como uma hipótese é testada

1. **Escrita.** Exige 30 contratos diferentes, em 3 dias ou mais, na mesma rede e coorte. Há no máximo 3 em teste por rede. O passado só escolhe a pergunta e não conta no teste.
2. **Teste.** 60 contratos novos, em 7 dias ou mais, cada contrato uma vez. O prazo é de 45 dias. A amostra fecha por quantidade, nunca por resultado, e o parcial fica oculto.
3. **Resposta, uma só vez.** Compara os pontos por oportunidade com os das regras em vigor. Para ser "melhor", o limite de baixo precisa ficar acima de zero, também com custos piores. Criadores e dias são tratados como grupos, porque tokens do mesmo criador não são provas separadas.
4. **Muitas tentativas.** Cada hipótese a mais de uma rede tem um erro aceito menor. Em cada rede, a soma fica abaixo de 5%, e a contagem não recomeça com outra coorte. As três redes juntas podem chegar a 15%.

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

- Nenhuma hipótese foi escrita com dado real. A primeira só pode aparecer depois de 30 contratos encerrados em uma rede.
- Cada oportunidade é vista sozinha, sem o saldo e as vagas da carteira. Uma regra que segura posições por mais tempo ocuparia vagas, e isso não é descontado.
- A entrada adiada não refaz os filtros.
- O imposto de venda é o conhecido na decisão. Uma mudança posterior só aparece se virar alerta.
- O registro acompanha um número limitado de recusas ao mesmo tempo. As que ficam sem vaga não entram, e por isso as recusas são uma amostra por ordem de chegada.
- Na BNB, a comparação com as operações reais do agente só será medida com o registro em uso. Se a distância passar de 5 pontos, a hipótese termina sem julgamento.

## 7. Arquivos e testes

`src/290` a `src/294` e `tests/Hipoteses.cs`, com 13 grupos `p2 hipoteses`. Durante a revisão, um teste falhou às vezes: a tela e a passada liam as listas enquanto o arquivo era gravado. As listas agora são trocadas inteiras, e o grupo `p2 hipoteses leitura`, que falhava em 3 de 3 execuções antes da correção, passa em 4 de 4. Pasta `estudos-cadeia/hipoteses`, limite de 50 MB: ao chegar nele, para de escrever hipóteses novas e não apaga nada.
