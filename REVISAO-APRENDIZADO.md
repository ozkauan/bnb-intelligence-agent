# Base de dados para aprendizado (Frente D da rodada P0)

Escrito em 28/12/2026. Situação: **implementado em branch, não publicado**. Base: contratos compartilhados da rodada (`docs/memoria/CONTRACTS.md`), sobre a 526.

O programa passa a guardar o que sabia no momento de cada oportunidade, rejeição, aprovação e entrada, e, em outro registro, o que aconteceu depois. **Nenhum modelo é treinado nem usado, e nada disto participa de compra ou venda.** A coleta vem ligada porque não faz nenhuma consulta: ela só escuta o que o programa já recebe. Pode ser desligada em Configurações.

## O que foi feito

| Parte | Arquivo |
|---|---|
| Esquema S1: 53 campos, com fonte, unidade e natureza (observado, calculado ou estimado) | `src/131-AprendizadoAmostra.cs` |
| Resultados em 5, 15, 30, 60 e 120 minutos | `src/132-AprendizadoResultado.cs` |
| Coleta, limites, retomada e contagem do que ficou de fora | `src/133-AprendizadoColeta.cs` |
| Conferência, divisão por tempo, exportação e relatório de prontidão | `src/134-AprendizadoDados.cs` |
| Ligação com a janela, em **Laboratório › Segurança e dados** | `src/135-JanelaAprendizado.cs` |
| Modo diário no arquivo do histórico, usado só por esta base | `src/18-Historico.cs` |

Fora desses, há uma linha em `33` e uma em `84-JanelaRejeicoes`, para saber dos pools esvaziados, e o botão em `100-JanelaEstudosCadeia`. **Nenhum arquivo de decisão mudou:** o hash continua `e40193a7311eaaef`.

## Regras

**Amostra (A1).** Uma oportunidade é um pool por 125 minutos, o tempo que um resultado leva. Assim, duas oportunidades do mesmo pool nunca dividem o resultado. A primeira avaliação sempre entra. Depois, uma rejeição só entra se outro filtro recusou, com 5 minutos de intervalo e no máximo seis amostras por oportunidade. A aprovação entra uma vez e a entrada simulada entra sempre, com a posição, que a liga ao histórico permanente.

**Sem futuro.** Cada grupo de campos leva a hora em que o programa recebeu a resposta. O que chegou um instante depois do momento fica de fora inteiro. Os indicadores das frentes A, B e C vêm do quadro comum, só com o que já era conhecido. A conferência repete essas regras ao ler os arquivos.

**Dado ausente.** Cada campo tem valor ou o motivo da falta: não consultado, não enviado, falha, chegou depois ou valor inválido. Nunca zero.

**Resultado.** Bruto, líquido estimado com os custos do momento, máxima, mínima, quando ocorreram, liquidez, possibilidade estimada de saída e colapso.
- O estado é **observado**, **parcial** (houve mais de 90 segundos sem preço) ou **desconhecido**, com o motivo.
- Imposto desconhecido não dá líquido. O valor sem imposto fica em outro campo, como teto.
- **Colapso** é liquidez de até 10% da inicial em duas leituras seguidas, com ao menos 10 segundos, mesmo com o preço parado. É repetição da mesma fonte, e não prova na blockchain. Uma leitura só é suspeita.
- Preço dez vezes maior ou quase zero espera uma segunda leitura. Se o preço e a liquidez somem juntos, a perda conta: descartá-la esconderia os piores casos.
- Mudança do relógio acima de 30 segundos encerra o que estava aberto, com o motivo.

**Divisão (D1).** 60% treino, 20% validação e 20% teste, pela hora, nunca por sorteio. O mesmo contrato, criador ou financiador fica em uma parte só. Endereço comum a mais de 20 contratos é tratado como plataforma e não liga ninguém. A amostra cujo resultado atravessa o corte sai. Os cortes ficam no manifesto, para um estudo poder guardar os seus.

**Exportação.** O botão acrescenta à pasta escolhida só o que é novo. São arquivos separados para amostras, resultados, indicadores, cobertura, divisão e dicionário, mais o manifesto e o relatório. Arquivo cortado ou de outra base faz tudo ser refeito, e o programa avisa. O pacote de diagnóstico leva só o relatório, sem amostras.

**Relatório de prontidão.** Descreve quantidade, resultados, cobertura, ausências, vieses e limites. Ele nunca declara que há dados suficientes, e não mostra os resultados da parte de teste.

## Hipóteses

| Hipótese | Resultado | Evidência |
|---|---|---|
| A coleta pode funcionar sem nenhuma consulta nova | **Confirmada** | Teste com contagem de requisições: zero |
| Só escutar basta para todos os horizontes | **Refutada** | Em uma sessão real reproduzida, há preço em 63% dos casos aos 5 min, 27% aos 15, 75% aos 30, 26% aos 60 e 73% aos 120 |
| Ignorar os resultados desconhecidos distorce a base | **Confirmada em parte** | Na mesma sessão, os pools sem preço em 60 min começaram com liquidez mediana menor. Uma sessão só |
| A coleta não muda decisões | **Confirmada** | 84.076 linhas de `--decisoes` iguais às da 526 |
| Pools vazios chegam pelas cotações comuns | **Refutada** | Vêm em uma lista à parte. Sem a ligação nova, os piores casos sumiriam |
| Os dados já bastam para treinar | **Inconclusiva** | A base começa vazia, e uma sessão não cobre dias nem mercados diferentes |

## Consumo medido

Medido no Linux, com uma sessão real de 10,4 horas reproduzida no próprio coletor.

| Recurso | Medida |
|---|---|
| Requisições | 0 |
| Tempo na tela | 0,3 ms por segundo em média, 45 ms no pior caso |
| Memória | Cerca de 2 MB com 360 amostras abertas |
| Disco | 5,7 MB em 10,4 horas, ou 0,6 MB compactado. Estimativa de 1,3 MB por dia, mais quando os outros estudos estiverem ligados |
| Limite | 480 MB. Ao chegar nele, a coleta para e avisa. Nada é apagado |
| Leitura para o relatório | Cerca de 0,6 ms por registro, em segundo plano, com pausa proporcional ao tamanho |
| Código | 74 KB dos 90 KB reservados |

## Testes

`tests/Aprendizado.cs`, com dados inventados, em onze grupos: amostra, resultado, coleta, retomada, arquivos por dia, divisão, futuro, exportação, relatório, janela e consumo. Cobrem API indisponível, relógio incorreto, queda durante a coleta, estado ilegível, linha cortada, dia apagado, colapso com preço congelado, LP sem informação, falta de vaga e características sem futuro. Para rodar: `Testes.exe --so aprendizado`. Para preparar os arquivos fora do programa: `Testes.exe --aprendizado <cópia da pasta> <destino>`.

## Limites

1. Aos 15 e 60 minutos falta preço em quase três de cada quatro casos. Melhorar isso exige consultas, que dependem da cota da Frente C e continuam desligadas.
2. Entre duas leituras o preço não foi visto. Máxima e mínima são as observadas.
3. O líquido é estimado para o valor configurado. Não prova que a venda seria aceita.
4. Só há tokens que o programa encontrou. Curvas e pools sem liquidez são contados, sem amostra.
5. Quando várias carteiras avaliam o mesmo token, a amostra guarda as que reavaliaram naquele momento, e não todas.
6. Bundles, insiders, snipers, LP real e histórico de criadores aparecem só quando as frentes A e B os colocam no quadro.
7. Contratos sem criador conhecido contam como independentes, embora possam estar ligados.
8. Com meses de dados, o relatório leva minutos para ser refeito.
9. Voltar à 526 não apaga nada: ela apenas ignora a pasta `estudos-cadeia/dados`.
