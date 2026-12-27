# As três operações da validação da 521, comparadas com a 524

27/12/2026. Somente simulação. Horários, valores em dólar e identificação da sessão ficam fora deste arquivo, porque o repositório é público. O detalhe completo está nos arquivos do projeto do Kauan.

**Resultado:** a 524 não faria duas das três compras nos momentos em que a 521 comprou. Faria a terceira, um ciclo de cotação mais tarde e um pouco mais barata, com a mesma estratégia e o mesmo perfil, e terminaria com ganho. Nenhum dos três casos mostrou regressão na 524.

São três operações. Elas não provam rentabilidade e não foram usadas para ajustar nenhum parâmetro.

## Como a reconstrução foi feita

- O código real da 521 e o da 524 rodaram com um relógio simulado, recebendo as cotações do diagnóstico na ordem e na hora em que chegaram.
- O código da 521 repetiu as três operações com o mesmo resultado, até a última casa gravada.
- Nenhuma decisão usou preço futuro. Nenhuma cotação do Shadow comprou ou vendeu, e nenhum preço foi inventado.
- Onde o registro acaba, a resposta é "dados insuficientes".

## Tabela das três operações

| Cenário | GMC | 量子狗 | POPCZ |
|---|---|---|---|
| Estratégia e perfil | Momentum, Moderado | Narrativa, Agressivo | Momentum, Agressivo |
| A. 521 histórica | Ganho | Perda | Ganho |
| B. 524 completa | Não compra naquele momento | Não compra naquele momento | **Compra cerca de 26 s depois, 0,9% mais barato. Ganho 15% menor** |
| C. Entrada histórica forçada, saídas da 524 | Ganho maior | Perda quase igual | Idêntico à 521 |
| D. Entrada na primeira confirmação válida | Igual a B | Igual a B | Igual a B |
| E. Dados insuficientes | Compra posterior e instante exato da venda forçada | Compra posterior e instante exato da venda forçada | Efeito do relógio atrasado nos indicadores e uma possível observação anterior |

## GMC

- **521:** comprou com a mesma cotação que tinha criado a ordem. Vendeu a segunda metade com uma cotação do scanner cerca de 30 segundos mais velha que a do monitor.
- **524:** espera outra cotação. Ela mostrou queda de quase 5% em 5 minutos, e a ordem foi cancelada.
- **Saída forçada:** a 524 recusa a cotação velha e vende na seguinte.

## 量子狗

- **521:** comprou durante perda de força, com a mesma cotação da ordem. A nota de narrativa estava exatamente no mínimo e vinha só do volume do grupo, sem nenhuma evidência social. Só o perfil Agressivo aceitava a pontuação.
- **524:** a cotação seguinte mostrou queda de quase 5% em 5 minutos, e a ordem foi cancelada.
- **Stop:** correto nas duas versões. Perda de 19,46% não vende, e a leitura seguinte, de 20,36%, vende.

## POPCZ

| Pergunta | Resposta |
|---|---|
| A 524 compraria? | **Sim.** A foto que cria a ordem não a executa. A compra sai na cotação nova seguinte, dentro dos 45 s da fila |
| Estratégia e perfil mudam? | Não. Momentum e Agressivo, com pontuação 41. O Moderado pede 45 |
| Por que entrou? | Alta de 17,6% em 5 minutos, estrutura "Alta HH/HL", volume 1,36 vez o do período anterior, mais compras que vendas, preço confirmado em duas fontes, contrato verificado e impostos de 0% e 1% |
| A venda parcial aconteceria? | **Sim, 1 minuto antes.** Com a entrada mais barata, o alvo de 30% líquido é atingido. Na 521 a mesma cotação dava 29,85% |
| Como o trailing age? | Vende quando o resultado total cai 12 pontos abaixo do pico. Com pico de 57,48%, o limite era 45,48%. Uma leitura de 46,57% manteve, e a seguinte, de 43,71%, vendeu |
| Alguma cotação antiga atrapalhou? | Na 521, o preço em uso voltou a uma foto anterior 27 vezes. **Nenhuma causou venda.** A compra usou a mesma foto da ordem, defeito já conhecido |
| Havia sinal de continuação depois da parcial? | Sim, por alguns minutos: volume e preço subiram. Na venda final, o volume já tinha caído para menos da metade e o preço recuava 8,55% em 5 minutos |
| A saída respeitou as regras? | **Sim**, nas duas versões |

Por que a 524 ganha menos aqui: a venda parcial ocorre antes, a um preço menor. É efeito do caminho deste preço, não uma regra pior. Em outro caso, o efeito pode ser o contrário.

**Limite importante:** o relógio do computador estava cerca de 3 minutos atrasado. A estrutura e a razão de volume dos três casos vieram de candles com esse atraso. Com a hora corrigida, esses indicadores poderiam ser outros, e as entradas também. Os candles não ficam no diagnóstico, então isso é inconclusivo.

## O custo da nova regra de cotações

Quando a 524 não sabe se uma cotação é mais nova que a atual, ela espera a próxima, inclusive no stop. Nos dois primeiros casos, a espera foi de 12,6 segundos na mediana e 29,9 segundos no percentil 90. **Um stop da 524 pode agir até cerca de 30 segundos depois do da 521.** No POPCZ não houve nenhuma espera durante a posição. Nenhum stop, alvo ou valor de entrada foi mudado.

## Testes permanentes

Ficam em `tests/Operacoes521.cs`, com contratos fictícios e só os campos públicos de mercado:

| Teste | O que garante |
|---|---|
| `524 operacao GMC entrada` | A foto incerta não confirma, e a queda seguinte cancela a ordem |
| `524 operacao GMC saida` | A foto antiga não vende |
| `524 operacao quantico entrada` | A foto da ordem não executa, e nota 64 não forma setup |
| `524 operacao quantico saida` | 19,46% não vende, 20,36% vende, e a cotação incerta espera |
| `524 operacao POPCZ entrada` | A foto da fila não executa, e a cotação seguinte compra no preço dela |
| `524 operacao POPCZ saida` | Parcial e trailing nos passos certos, com a entrada histórica e com a da 524 |
