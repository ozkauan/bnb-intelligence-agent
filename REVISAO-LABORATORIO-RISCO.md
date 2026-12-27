# Laboratório de risco (experimental)

Item 4 da segunda revisão do PR 16. PR independente, sobre o PR 16. Não muda o motor, a coorte, o número da build, os limites nem o valor de entrada. Não precisa entrar na mesma versão.

**Situação dos dados:** só foi testado com dados fictícios. As duas operações do diagnóstico não geram estatística, e um teste garante que a tela se recusa a mostrá-la.

![Aba Risco, com dados fictícios](docs/interface/53-laboratorio-risco.png)

## O que existe em Laboratório › Risco

| Pedido | Como foi feito |
|---|---|
| **A. Monte Carlo** | 1.000 períodos, cada um com a mesma quantidade de dias das capturas. Blocos de 6 horas do dia local, sorteados inteiros e sempre para a mesma parte do dia |
| Agrupamentos | Operações simultâneas, sequências e horas vazias do bloco continuam juntas. Todos os tamanhos usam os mesmos sorteios |
| Distribuições | Resultado, drawdown, sequência de perdas e tempo abaixo do pico, nos percentis 5, 25, 50, 75 e 95 |
| Incerteza | Intervalo de 95% da média por operação. As frequências dos limites são repetidas só com a primeira e só com a segunda metade dos dias |
| Semente | Fixa. Os mesmos dados dão sempre a mesma resposta |
| Bloqueio | Exige 60 operações, 10 horas distintas, 80% de cobertura, nenhum arquivo de captura perdido e 7 dias inteiros. Sem isso, nenhum percentil aparece |
| **B. Risco da carteira** | Frequência de perda diária, de sequência de perdas e de drawdown, tempo abaixo do pico, queda não recuperada, capital comprometido junto e entradas recusadas por exposição |
| **C. Atrasos** | 1, 3, 5 e 10 segundos a mais, na entrada, na saída e nas duas |
| **D. Eficiência** | Média com intervalo, retorno sobre a entrada e sobre o capital comprometido, resultado sobre queda, custo, cobertura e resultado em cada terço do tempo |

Um valor que não cabe nos limites aparece como **ND**, porque zero operações não significam zero risco. Não há nota, ordem de preferência nem sugestão de valor.

## Regras do atraso

- A decisão fica onde estava. Só a execução espera.
- Vale a primeira cotação **lida depois do atraso**. Uma leitura anterior que chegue tarde é ignorada.
- Se não houver leitura em até 10 segundos depois do momento pedido, a operação fica sem dado. Nenhum preço é interpolado.
- Na entrada, a tolerância de preço do agente continua valendo. Se o preço fugiu, a ordem não executa.
- A tela mostra o atraso real mediano. Com o monitor de 5 segundos, pedir 1, 3 ou 5 segundos costuma usar a mesma leitura. **As capturas não distinguem esses três atrasos entre si.**
- Fora das posições acompanhadas, as leituras são mais espaçadas e muitas operações ficarão sem dado. É o resultado correto.

## Limites

- **O sorteio usa a carteira simplificada**, que não vê perda aberta, falta de cotação nem quarentena. As frequências de perda diária e de drawdown podem estar subestimadas. A carteira com as regras do agente está na aba Tamanho da entrada, sem sorteio.
- Sortear dias não cria informação. Com poucos dias ruins nas capturas, o risco de cauda fica subestimado.
- Um bloco pode aparecer mais de uma vez no mesmo período, o que repete um token que o agente não compraria duas vezes.
- Dependência maior que 6 horas entre blocos se perde.
- As capturas guardam 14 dias. O estudo não prevê o que acontece em outro mercado.
- Os 7 dias, os 10 segundos e os blocos de 6 horas são escolhas minhas, feitas antes de ver qualquer dado real, e podem ser revistas.

## Testes

| Grupo | O que prova |
|---|---|
| `risco atraso de execucao` | Atraso zero é a simulação original em 300 caminhos. Trocar os preços depois da cotação usada não muda nada. Só preços capturados. Lacunas, leitura antiga e tolerância |
| `risco sorteio de dias` | Um dia ruim em dez aparece perto dos 65% esperados pela conta exata. Simultâneas continuam juntas, a noite não vira tarde e a semente repete |
| `risco amostra insuficiente` | 6 dias, 59 operações, cobertura baixa, arquivo ausente e as duas operações do diagnóstico |
| `risco tela` | Não muda parâmetros, carteiras nem ordens. ND para o que não cabe. Leituras a cada 30 s não medem atrasos de segundos |
