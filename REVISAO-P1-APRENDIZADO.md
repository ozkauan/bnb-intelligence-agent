# Rodada P1, frente G: aprendizado supervisionado em Shadow

30/12/2026. Situação: **em revisão**, sem merge, publicação ou número de build. A opção vem **desligada**. Nenhum modelo compra, vende, bloqueia ou muda parâmetro, e nenhum é promovido sozinho.

## Resultado

A infraestrutura funciona de ponta a ponta. **A base ainda é insuficiente nos nove alvos**, e por isso não há modelo pronto para usar. O que falta está na tabela "O que falta".

No exercício com uma sessão real, cinco modelos puderam ser treinados. Os de colapso erraram menos que a regra simples. Isso é **exploratório**: foram dois dias, sem intervalo de confiança e sem saber quais tokens têm o mesmo criador. O teste reservado não foi aberto. Acertar um colapso também não é lucro, e nada aqui mede rentabilidade.

## O que foi feito

| Arquivo | Conteúdo |
|---|---|
| `src/136-ModelosDados.cs` | Alvos, registro de atributos com a hora de cada um, respostas, grupos e exclusões |
| `src/137-ModelosTreino.cs` | Regra de um corte, regressão logística, árvores pequenas, calibração e medidas |
| `src/138-ModelosAprendizado.cs` | Treino, abstenção, arquivo do modelo, mínimos e abertura do teste |
| `src/139-ModelosSombra.cs` | Previsões em Shadow, deterioração e relatórios |
| `src/139-JanelaModelos.cs` | Tela **Laboratório › Experimentos › Modelos**, treino em segundo plano, exportação só de textos |
| `src/133` a `src/135` | Aviso de amostra gravada, leitura dos cortes congelados e reaproveitamento da leitura |

São três perguntas, cada uma em 30, 60 e 120 minutos: a liquidez entra em colapso, há saída utilizável, o resultado chega a ser medido.

| Pedido | Como ficou |
|---|---|
| Versão de dados e modelos | Regras A1 e R1, identidade dos dados, e um arquivo selado por modelo. Os mesmos dados dão o mesmo nome. Arquivo alterado é recusado e não é apagado |
| Hora de cada atributo | A hora é a que o programa registrou. Valor sem hora, ou conhecido depois da amostra, fica fora, é contado e impede o treino |
| Separação no tempo | Só com os cortes congelados da base. Dentro do treino, quatro períodos em ordem, com 125 minutos de distância |
| Vazamento entre parentes | Contrato, criador, financiador e família de código ficam em uma parte só. Família com mais de 20 contratos é plataforma e não liga ninguém |
| Dados sintéticos | Não entram no treino do mercado real, e um modelo de ensaio não pode observar o mercado |
| Regras simples | Média, decisão do agente e o melhor corte único. Um modelo complexo só é escolhido se ganhar por mais de um erro padrão |
| Calibração | Feita com previsões fora da amostra. O erro médio é mostrado junto do que o acaso daria |
| Fora do conhecido | Distância aos exemplos do treino. Acima do limite, o modelo se abstém |
| Abstenção | Só responde na faixa em que o erro máximo fica em 10%, com 90% de confiança, na validação |
| Deterioração | Compara previsão e resultado de grupos novos e a mudança de cada atributo. O estado é um aviso, e não desliga nem religa nada |
| Prontidão | Relatório automático com os números que existem e os que faltam |

Um modelo só tem dois estados, "exploratório" e "candidato". Candidato quer dizer que vale abrir o teste e observar por mais tempo, por decisão de uma pessoa.

## O que falta

Medido em uma cópia de cerca de 26 horas de uma sessão da 521, com 4.310 amostras, das quais 3.241 entraram na divisão. Nenhum valor do futuro foi encontrado.

| Mínimo | Colapso | Saída utilizável | Exigido |
|---|---|---|---|
| Dias diferentes | 2 | 2 | 14 |
| Amostras com criador, financiador ou família conhecidos | 0% | 0% | 50% |
| Grupos na validação, com e sem o evento | Sem o evento: 76, 12 e 58 | Com o evento: 15, 1 e 7 | 100 de cada |
| Respostas conhecidas | Atinge | 26%, 28% e 30% | 50% |
| Teste, com e sem o evento | Não atinge | Não atinge | 100 de cada |

Onde há três números, eles são de 30, 60 e 120 minutos. Os 0% de parentesco vêm em parte da cópia, que não guarda o endereço do criador. O principal motivo de saída desconhecida é o imposto ausente na amostra: 1.775 casos.

O caminho para completar é manter a coleta ligada por pelo menos 14 dias, com cotação suficiente aos 30, 60 e 120 minutos, e ligar os estudos que leem criador e família de código.

## Exercício com a sessão real

Validação, sem abrir o teste. Perda menor é melhor.

| Alvo | Perda: modelo e regra simples | AUC | Respondeu | Errou, do que respondeu | Casos sem colapso que receberam alerta |
|---|---|---:|---:|---:|---:|
| Colapso em 30 min | 0,342 e 0,522 | 0,913 | 62,4% | 4,5% | 10,3% |
| Colapso em 120 min | 0,261 e 0,472 | 0,909 | 87,6% | 6,8% | 36,1% |
| Medição em 30, 60 e 120 min | 0,603 e 0,678; 0,335 e 0,352; 0,632 e 0,732 | 0,838; 0,656; 0,830 | 0% | sem resposta | |

- Colapso em 60 minutos e saída utilizável **não foram treinados**: faltam casos.
- A faixa em que o modelo responde foi escolhida nesta mesma validação. Só o teste, ainda fechado, mede o erro sem esse favor.
- A vantagem no colapso continua nos pools de até 60 minutos e na metade menos parecida com o treino, onde a perda sobe de 0,342 para 0,498.
- O alerta de 120 minutos atinge 36% dos pools que não caíram, em uma base em que 84% caem. Não serviria como bloqueio.
- Colapsos repetidos do mesmo criador, com valores de abertura iguais, podem estar inflando o resultado. A frente F viu essa repetição por outro caminho. Sem criador e família conhecidos, a contagem de grupos independentes é otimista.

## Hipóteses

| Hipótese | Situação | Evidência |
|---|---|---|
| Já há dados para treinar um modelo confiável | **Refutada** na sessão medida | Tabela "O que falta" |
| Um modelo simples prevê o colapso melhor que uma regra de um corte | Inconclusiva, com sinal a favor | Uma sessão, dois blocos de quatro horas na validação. O intervalo exige dez |
| É possível prever a saída utilizável | Inconclusiva | 1 a 15 grupos com o evento na validação |
| A ferramenta inventa vantagem onde não há | **Refutada nos testes** | Quatro mundos sem relação e dois alvos: nenhuma vantagem falsa em oito treinos |

## Estudos do Duet

Os ZIPs originais não estão no projeto. O trabalho partiu do PDF da revisão, e nenhum protótipo foi copiado.

| Estudo | O que foi aproveitado |
|---|---|
| 08 e 13 | A rede faz parte da identidade, e os bloqueios de treino viraram testes. O prazo dos cenários artificiais não foi usado |
| 14 | O resultado de desempenho não foi usado como referência, porque ainda não foi conciliado |
| 25 | Cada horizonte é um alvo separado, sempre contra a regra simples. Os horizontes de 4, 24 e 72 horas não cabem na coleta atual, que acompanha 125 minutos |
| 36 | Distância de Gower, usada só para dizer que a amostra é diferente |
| 38 | Erro máximo de 10% com abstenção. A regra foi fixada antes de abrir o teste, e cada abertura fica registrada |

## Defeitos encontrados durante o desenvolvimento

| Defeito | Causa | Correção e teste |
|---|---|---|
| Uma leitura ausente era contada como vazamento e impedia o treino | A hora era exigida até de quem não tinha valor | Leitura sem valor é ignorada. `p1 modelos atributos` |
| Um valor absurdo parecia conhecido | A distância cortava no maior valor visto | O excesso agora conta. `p1 modelos treino` |
| Probabilidades certas eram reprovadas com poucas amostras | O erro médio nunca é zero por acaso | O limite de 5 pontos vale além do acaso. `p1 modelos treino` |

Nenhum deles existe em versão publicada.

## Verificação

- 13 grupos `p1 modelos`, em `tests/Modelos.cs`. Trocar todos os dados depois do corte não muda o modelo.
- Decisões do motor: 84.076 linhas idênticas às da base da rodada, com e sem os estudos. Os arquivos de decisão não citam nenhuma classe dos modelos, e isso é um teste.
- Nenhuma consulta à rede.

| Consumo no Linux | Medido |
|---|---|
| Cada previsão | Cerca de 0,2 ms fora da tela, e 514 bytes no disco |
| Cada modelo guardado | 36 a 60 KB |
| Treino dos nove alvos com 4.310 amostras | Cerca de 12 s, em segundo plano e com prioridade baixa, sem contar a leitura da base |
| Limite de espaço | 100 MB. Ao chegar nele, para de prever e avisa, sem apagar |

## Limites

- Só BNB Chain. Um modelo recusa outra rede e outra coorte. Solana e Ethereum ainda não têm amostras deste tipo.
- Quem entra em colapso é percebido mais cedo do que quem sobrevive, porque o sobrevivente precisa de uma leitura no fim do prazo. O relatório mostra a frequência mínima e a máxima contando os desconhecidos.
- Uma saída "possível" é uma estimativa pela liquidez e pelos impostos conhecidos. Não é uma venda feita.
- A família de código e os outros sinais da frente F já são lidos quando existirem. Ainda não foram usados com dados reais.
- As medidas foram feitas no Linux com Mono. No Windows, só a suíte automática.

## Ligar, desligar e voltar atrás

1. Em Segurança e dados, exportar a base e congelar os cortes.
2. Na tela Modelos, treinar com essa pasta. Isso não liga nada.
3. Escolher um modelo em "Observar em Shadow" e ligar "Modelos" em Configurações. As previsões ficam em `estudos-cadeia/modelos`.
4. Para parar, desligar a opção. Reverter o PR não toca nos dados de aprendizado, nas carteiras nem na coorte.
