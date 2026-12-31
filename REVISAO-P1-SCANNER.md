# Scanner e descoberta antecipada

Frente B da rodada P1, 30/12/2026. **Em revisão**: sem merge, publicação ou instalação. Desligada por padrão. Nenhuma estratégia, stop, alvo, limite, perfil ou filtro mudou.

O repositório é público. Dos diagnósticos reais só aparecem contagens e tempos do scanner, sem sessão, hora, token ou operação.

## 1. Conclusão

- **O estudo 23 está certo, e a causa foi achada.** Com ciclo de 30 s, a página de pools novos só é baixada a cada 180 a 240 s. O scanner pede a página a cada 90 s, mas a memória dela vale 120 s, e uma resposta da memória reinicia os 90 s.
- **Essa página decide quase toda a descoberta.** Em 1.592 de 1.603 pools com liquidez (99%), a primeira cotação veio nos 12 s seguintes a uma renovação. Encurtar o ciclo de 30 s não resolveria.
- **Existe agora um scanner candidato, em Shadow.** Ele lê a criação dos pools na BNB Chain, junta os pools do mesmo token, põe tudo em uma fila com prioridade e volta a olhar os recusados por motivo passageiro. Nada dele chega ao agente.
- **O ganho de tempo só foi medido por simulação.** O tempo entre a criação e a primeira cotação cairia de cerca de 2 min 40 s para 45 s a 70 s, se a fonte listar o pool em até 60 s. Falta medir na rede real.
- **Ver antes não é ganhar mais.** Nada aqui mostra que os tokens extras são bons.

**O que não foi testado:** a rede real. Este ambiente não alcança os nós nem as fontes. Os arquivos ZIP dos estudos do Duet não estão no projeto, e a comparação usou o PDF.

## 2. Hipóteses

| # | Hipótese | Estado | Evidência | Correção ou decisão |
|---|---|---|---|---|
| B1 | A renovação chega a 240 s com ciclo de 30 s | **Confirmada** | Código do próprio scanner em `p1 descoberta renovacao do scanner atual`: 240 s com ciclos de 29,9 s. Registros da 521, em 8 sessões: mediana de 210 a 240 s. O maior foi de 240 s em sete delas e de 330 s na que esgotou o orçamento da fonte | Seção 3. A correção mexe na descoberta do motor e **espera autorização** |
| B2 | A causa é a frequência do ciclo | **Refutada** | A espera vem de 90 s e 120 s combinados, e não dos 30 s | Não acelerar o ciclo |
| B3 | A demora sempre existiu | **Refutada** | Em duas sessões anteriores à memória de 120 s, o intervalo era de 120 s. A memória entrou na build 510 | Defeito introduzido junto com o orçamento da fonte |
| B4 | A página perde pools que nunca são vistos | **Inconclusiva** | Ela traz 20 linhas. As renovações trouxeram até 18 tokens novos, e o registro antigo não guarda a página inteira | A medição passa a contar as páginas sem nenhuma linha repetida, e a cadeia mostra o que faltou |
| B5 | Ler a cadeia antecipa a primeira cotação | Confirmada **só na simulação** | Seção 5 | Ligar o candidato e medir |
| B6 | Tokens recusados por motivo passageiro são esquecidos | **Confirmada** | De 1.601 saídas do radar com um motivo que pode passar, 579 (36%) voltaram. Nas outras ninguém olhou de novo | Reavaliação em Shadow |
| B7 | Os recusados que passam depois são boas oportunidades | **Sem dados** | | O candidato mede. Ver a seção 7 |

## 3. O defeito da renovação

**Causa.** Três regras, cada uma razoável sozinha:

1. O scanner só pede as páginas da GeckoTerminal se passaram 90 s desde o último pedido.
2. A resposta fica 120 s na memória do programa.
3. O relógio dos 90 s reinicia **mesmo quando a resposta veio da memória**, falhou ou foi recusada pelo orçamento próprio.

O segundo pedido cai entre 90 e 120 s, recebe a cópia e reinicia a espera. A página nova só vem no terceiro. Com orçamento esgotado, passa de 300 s.

**Impacto.** Da criação à primeira cotação, nos pools com liquidez criados durante cada sessão:

| | Intervalo real da página, mediana | Criação até a primeira cotação, mediana | 95% |
|---|---:|---:|---:|
| Antes da memória de 120 s (2 sessões, 292 pools) | 120 s | 105 e 127 s | 207 e 230 s |
| Com ela (7 sessões com pools medidos, 1.311 pools) | 210 a 240 s | 144 a 188 s | 270 a 333 s |

As sessões são de horas e mercados diferentes, então a diferença não é só do defeito. O horário da criação foi corrigido pelo atraso do relógio do computador, o mesmo em todas as sessões. Da primeira cotação à primeira avaliação do motor o tempo é pequeno: mediana de 1,2 s e 95% até 12,8 s na maior sessão.

**Correção proposta, não aplicada.** Só reiniciar os 90 s quando a página foi de fato baixada. Volta o intervalo de 120 s, sem mudar filtro. Ela muda quais tokens o agente vê e quando, então muda a coorte. Também aumenta os pedidos à GeckoTerminal, a fonte com menos folga: de cerca de 17 para 30 por hora em cada uma das duas páginas. Precisa da autorização do Kauan.

## 4. O que foi feito

Duas opções em Configurações, **as duas desligadas**:

| Opção | O que faz | Consultas |
|---|---|---|
| Medição do scanner | Anota renovação da página, criação, primeira cotação, primeira avaliação e recusas | Nenhuma |
| Scanner experimental | O mesmo, mais o candidato. Exige também o acesso experimental à BNB Chain | No máximo 3 à cadeia e 3 ao DEX Screener por minuto. Nenhuma à GeckoTerminal |

O resultado aparece em **Laboratório › Experimentos › Scanner** e em **Segurança e dados**, e vai no diagnóstico em `descoberta_*.csv`.

**Descoberta.** A cada 60 s, os eventos das fábricas da PancakeSwap V2 e V3. Um par sem moeda conhecida ou ilegível é contado, e nunca adivinhado. Uma parada longa vira um buraco declarado, e não um período observado.

**Um token, um caso.** O endereço é a identidade, em maiúsculas ou minúsculas. Nome e símbolo nunca são. O mesmo evento lido duas vezes não conta duas vezes, e outro pool do mesmo token entra no mesmo caso.

**Fila.** Uma consulta leva até 30 tokens e tem três partes: primeira cotação (12), resultado de quem já tem preço (10) e reavaliação (8). O que uma não usa passa para as outras, e quem cedeu a vez é contado. Um pool sem cotação é perguntado cada vez menos, por 60 minutos. O candidato espera quando o monitor de posições está consultando ou falhou, quando a fonte limitou o agente e quando a cota acabou.

**Reavaliação.** Cada motivo de recusa do motor tem uma classe:

| Classe | Exemplo | Volta a olhar |
|---|---|---|
| Espera ou falha de fonte | Aguardando auditoria | 60 s, depois o dobro |
| Dado ausente | Volume não verificado | 120 s, depois o dobro |
| Medida de mercado | Liquidez abaixo do mínimo | 180 s, depois o dobro |
| Não passa logo | Alerta crítico, imposto, concentração | Nunca |
| Estado da carteira | Limite de posições | Não é do token |
| Não classificado | Texto que a regra não conhece | Nunca, e aparece na contagem |

São no máximo cinco vezes em 60 minutos, e só depois de o token sair do radar. **Os filtros são os do agente, sem mudança.**

## 5. Comparação

**Regra igual para os dois lados.** Só entram pools criados enquanto os dois olhavam. Cada um fica em um grupo: os dois viram, só o candidato, só o scanner atual, ou na cadeia sem cotação. O resultado é medido no mesmo pool aos 5, 15, 30 e 60 minutos. Quem perdeu a liquidez conta como −100%, e quem não tem medida aparece como desconhecido.

**Sobre os tempos reais da 521** (1.603 pools que o scanner viu), com o ritmo do candidato simulado. Quanto o DEX Screener demora para listar um pool novo não está nos registros, então é uma suposição:

| A fonte lista o pool | Candidato teria cotado antes | Criação até a cotação, mediana por sessão |
|---|---:|---:|
| Na hora | 1.538 (96%) | 33 a 52 s |
| Em 30 s | 1.538 (96%) | 43 a 52 s |
| Em 60 s | 1.467 (92%) | 67 a 71 s |
| Em 120 s | 1.041 (65%) | 105 a 129 s |

**Em um mundo inventado**, com a fila de verdade e a fonte listando em 30 s:

| Pools por hora | Scanner atual, mediana e 95% | Com o candidato | Nunca vistos pelo atual |
|---:|---:|---:|---:|
| 60 | 146 e 255 s | 58 e 85 s | 0 de 193 |
| 240 | 142 e 254 s | 59 e 85 s | 31 de 741 |
| 480 | 104 e 183 s | 57 e 92 s | 558 de 1.461 |

A última coluna só mostra que uma página de 20 linhas transborda quando nascem muitos pools. Ela não diz que isso acontece hoje.

## 6. Provas

- Doze grupos `p1 descoberta`: a renovação com o código do scanner, motivos contra os textos que os filtros produzem, eventos, fila, resultado, reavaliação, janela, falhas em cada pergunta à cadeia, fontes que mentem e caem, carga e simulação.
- Desligado, não há consulta, pasta nem registro. Ligado, a carteira e a lista de tokens do agente são as mesmas.
- 1.000 casos abertos, o limite: 0,5 ms por passada da fila e cerca de 0,1 s para gravar 1 MB a cada dois minutos.
- Decisões: 84.076 linhas idênticas às da base da rodada, com os estudos desligados e com todos ligados. O hash da parte que decide continua `10463bed6ef8e08c`.
- Suíte completa no Linux: 339.792 verificações, 0 falhas. O resultado do Windows fica no pull request.
- Consumo, em 480 ciclos: ouvir o programa custou 9 ms no total com tudo ligado, e 2,4 ms na pior vez.
- `Testes.exe --descoberta <pasta da sessão> [atraso do relógio em s]` repete a medição sobre um diagnóstico. Só imprime contagens e tempos.

## 7. Limites

- **Passar nos filtros de mercado não é aprovação.** Contrato, impostos, gráfico e cadeia não são consultados para os tokens extras. Subir 50% não quer dizer que a venda seria possível.
- **Um par pode nascer antes da liquidez.** A criação na cadeia é o começo do pool, e não da negociação.
- **Só PancakeSwap V2 e V3.** Outras corretoras e a curva da Four.meme ficam de fora.
- O histórico só tem pools que o scanner viu. Os que ele nunca viu não aparecem nas contas da seção 5.
- As sessões têm horas próximas e o mesmo computador. Não são confirmações independentes.
- As classes de recusa foram escritas depois de ver os dados da 521. São exploratórias.

## 8. Próximo passo

Depois de publicado e autorizado, ligar **Medição do scanner** e, com o acesso à cadeia, **Scanner experimental**. Antes de propor qualquer mudança no scanner do agente: 3 dias, 300 pools comparáveis e a mediana dos dois lados com a perda total incluída.
