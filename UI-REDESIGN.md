# Interface

## Cartão de PnL (02/01/2027, em revisão, com a build 530)

Modelo ZIKAO, editor novo, moedas, períodos e cartões das três redes. Tudo em [REVISAO-530-CARTAO](REVISAO-530-CARTAO.md).

## Reformulação ZIKAO (31/12/2026, em revisão, sem número de versão)

Todas as telas seguem o protótipo ZIKAO 69: identidade preta e laranja, logo Vigília 06 original, barra própria em cada tela, painéis com divisórias finas. Motor, regras, dados, arquivos e coorte não mudam. A matriz de cada função, os testes e o modo de desfazer estão em [REVISAO-ZIKAO.md](REVISAO-ZIKAO.md).

O que mudou de lugar:

| Função | Agora |
|---|---|
| Colunas, densidade e métricas do Pulse, cada uma com um botão | Um botão, Exibição |
| Descobrir | Mesma tela, com o nome Scanner |
| Telas que não cabem no cabeçalho | Menu Mais |
| Tabela de Narrativas › Temas | Lista de temas, detalhe do tema e tokens lado a lado |
| Texto do Replay | Divisão 70/30, tabela, três quadros e quatro gráficos |
| Saídas desligadas com posição aberta | Faixa vermelha em todas as telas, com o botão Religar saídas |

O restante deste documento conta a origem da interface, na build 520.

# Interface nova (build 520)

Referência principal: Axiom Pulse na BNB Chain. Referência secundária: GMGN Trenches. A organização se inspira nelas; identidade, ícones e textos são próprios. As regras visuais estão em [DESIGN-SYSTEM.md](DESIGN-SYSTEM.md).

**Não mudou:** motor de decisão, filtros automáticos, notas, limites, custos, confirmação de liquidez, saídas, carteiras, histórico, replay, estudos e atualizador. A coorte continua V7.3, então as amostras novas continuam comparáveis às da 519.

## O que havia na 519

- 12 abas com tabelas e caixas de texto padrão do Windows, sem hierarquia entre elas.
- Decisão do agente em uma frase cortada por perfil.
- Textos longos no lugar de dados: detalhe do token, carteira e narrativas eram blocos de texto.
- Tabelas apagadas e refeitas a cada ciclo, com perda de posição e piscada.
- Janela sem suporte a DPI: o Windows ampliava a imagem e borrava tudo acima de 100%.

## Decisão de arquitetura

| Opção | Resultado | Motivo |
|---|---|---|
| WinForms com desenho próprio | **Escolhida** | Funciona no atualizador já instalado, sem instalar nada |
| WPF | Descartada | O atualizador compila com uma lista fixa de bibliotecas que não inclui as de WPF |
| WebView2 com React | Descartada | Exige DLLs e runtime extras que o pacote de um único arquivo não leva |

Trocar para WPF ou WebView2 exigiria primeiro um atualizador novo instalado à mão em cada máquina. Fica como decisão futura.

A interface está em arquivos separados: componentes em `50` a `65`, telas em `46` a `49` e `66` a `67`. Os campos de regra do motor continuam sendo os controles originais; a tela nova apenas os mostra e altera.

## Onde ficou cada função

| Na 519 | Agora |
|---|---|
| Aba RADAR, filtros de pool, migração e liquidez, ordenação | Pulse (cards ou tabela) e Descobrir › Radar completo |
| "Copiar CA", "BscScan" | Menu do botão direito em qualquer token, mais copiar pool, DexScreener e Axiom |
| "Consultar GoPlus" | Botão Auditar no painel lateral, Atualizar evidências no Investigador |
| Aba INVESTIGADOR, "Consultar", dados manuais | Investigador (Evidências, Sinais, Holders, Dados manuais) e Ctrl+K |
| Aba AXIOM / BRAVE | Descobrir › Axiom / Brave |
| "Buscar em 4 redes" e teste isolado | Descobrir › Outras redes |
| Aba NARRATIVAS, RSS, textos, X | Narrativas (Temas, Notícias, Textos e X; desde a 523, também Social, Contas e eventos, Desempenho social e Conexão J7) |
| Aba PAPER TRADING, "Simular compra", "Vender 50%", "Vender tudo" | Portfólio (Visão geral, Histórico, Ordem manual) |
| Taxas, saídas, risco e custos, limites e filtros | Agente › Limites e custos |
| "Limites por perfil", "Prazos por setup" | Agente › Limites e custos, e Configurações |
| Aba AGENTE AUTO, "Só pesquisar", "Pausar só entradas", "Parar agente", F12 | Agente › Central e menu do estado no cabeçalho |
| Aba PERFIS / FUNIL | Agente › Etapas por perfil, e o fluxo na Central |
| Aba LABORATORIO, "Faixas de MC", CSVs | Laboratório (Resultados, Observações, Faixas de MC) e Exportar CSV |
| Aba PESQUISA PRO, validação, carteiras observadas, shadow | Laboratório (Validação, Carteiras observadas, Oportunidades rejeitadas) |
| Candles e mapa de transferências da PESQUISA PRO | Investigador |
| Aba REPLAY / TESTES, "Testar falhas", "Exportar capturas" | Replay |
| Abas DIAGNOSTICOS e LOGS, ZIP completo | Diagnósticos (Fontes, Bloqueios, Telemetria, Registros) |
| "Abrir pasta de dados", atualizações, documentação | Configurações |

## Acréscimos da build 521

| Informação | Onde está |
|---|---|
| Classe, motivo e bloqueios de cada token do ciclo | Agente › Funil do ciclo |
| Origem, validade, bloco e contradição de cada dado | Investigador › Origem e conferência |
| Cobertura, qualidade, atualidade, consistência, contrato, negociação e elegibilidade | Painel lateral, Qualidade da informação |
| Custos de cada operação | Portfólio › Custos |
| Resultado por sessão, dia, versão e estratégia | Portfólio › Resultados |
| Relatório do teste de 72 horas | Diagnósticos › Estabilidade |

As tabelas ordenam com um clique no cabeçalho: maior primeiro, menor primeiro e ordem original. Dados desconhecidos ficam sempre no fim. Nos cards, vários `ND` seguidos viraram um só aviso com a quantidade de dados que faltam. Detalhes em [REVISAO-521.md](REVISAO-521.md).

## Acréscimos da build 522

| Informação | Onde está |
|---|---|
| Carteira exibida acompanhando a do agente, ligada por padrão | Portfólio › Acompanhar o agente, e menu da carteira no cabeçalho |
| Aviso de que a carteira exibida não é a do agente | Cabeçalho em âmbar com "Agente: X", barra inferior e Portfólio |
| Capital em posição com liquidez suspeita | Portfólio › Liquidez pendente, e coluna Liquidez |
| Alta necessária para empatar e para ganhar 5%, 10%, 20% e 30% | Portfólio › Custos e Investigador › Evidências técnicas |
| Ficha de cada operação encerrada | Portfólio › Fichas |
| Critérios econômicos em Shadow | Laboratório › Critérios em teste |
| Cotações novas, repetidas, recusadas e congeladas | Diagnósticos, linha do monitor |

Detalhes em [REVISAO-522.md](REVISAO-522.md).

## O que é novo

- Três colunas independentes no Pulse, com busca, filtros, ordem, três presets, congelar, ocultar e largura ajustável.
- Painel lateral com a decisão do agente, regra por regra: atendida (✓), reprovada (✕) ou sem dado (?).
- Funil com a ordem real do motor e os motivos que pararam os tokens em cada etapa.
- Uso dos limites de risco, com as mesmas contas que o motor usa para bloquear.
- Linha do tempo só com eventos que aconteceram na sessão.
- Favoritar, acompanhar e ocultar tokens. São listas pessoais: **ocultar não impede o agente de avaliar nem de comprar no paper.**
- Imagem e links do token vindos do DEX Screener. São declarados pelo projeto e não foram verificados.
- Atalhos: Ctrl+K, Ctrl+F, Ctrl+J, Ctrl+1 a 4, setas, Enter, Esc e F12.

### Colunas do Pulse

| Coluna | Regra |
|---|---|
| Novos pares | Pool criado há até 24 horas, segundo o DEX Screener, sem migração confirmada |
| Em observação | Tokens que passam no mercado de algum perfil, estão em observação, fila, posição ou que você acompanha |
| Migrados | Só migração do Four.meme confirmada no contrato |
| Reta final (opcional) | Na curva do Four.meme com pelo menos 50% da arrecadação, lida no contrato |

"Em observação" ocupa por padrão o lugar de "Final Stretch", porque o agente só lê o andamento da curva dos tokens que investiga. Quem quiser pode trocar qualquer coluna por "Reta final": ela mostra apenas tokens com o andamento lido no contrato, nunca uma estimativa. Nos cards, esse andamento é a barra roxa.

Os filtros são só visuais. As preferências ficam em `interface-v1.json`, separadas das configurações do agente. Se esse arquivo estragar, o programa volta ao visual padrão e a simulação não é afetada.

## Testes

- Auto-teste do atualizador: monta todas as telas e confere o estado inicial, a separação entre filtro e motor, `ND` e a parada de emergência.
- `tests/Interface.cs`: percorre todas as telas e seções em 1366×768, 1440×900, 1536×864, 1920×1080, 2560×1440 e 3840×2160, com escala de 100%, 125%, 150% e 200% em parte delas, e procura controles que saem da área visível. Usa presets, filtros, atalhos e telas e confere que nenhum parâmetro, compra ou venda mudou.
- Os testes de resistência da 518 e da 519 continuam passando.

## Desempenho

Tempo mediano para receber cotações novas e atualizar a lista, mais a pintura completa da janela em 1920×1080. As duas versões foram medidas na mesma máquina (Linux com Mono), com os mesmos tokens fictícios:

| Tokens | Atualizar, 519 | Atualizar, 520 | Pintar, 519 | Pintar, 520 | Ciclo de decisão, 519 | Ciclo de decisão, 520 |
|---:|---:|---:|---:|---:|---:|---:|
| 10 | 1,6 ms | 1,1 ms | 6,4 ms | 22,0 ms | 10,8 ms | 18,6 ms |
| 50 | 4,4 ms | 2,3 ms | 9,2 ms | 34,3 ms | 36,4 ms | 34,6 ms |
| 100 | 6,2 ms | 4,6 ms | 8,5 ms | 37,9 ms | 53,0 ms | 61,0 ms |
| 300 | 22,4 ms | 10,8 ms | 8,9 ms | 38,0 ms | 175,5 ms | 155,7 ms |
| 500 | 47,0 ms | 23,1 ms | 9,2 ms | 39,2 ms | 244,5 ms | 282,6 ms |
| 1000 | 162,9 ms | 40,7 ms | 8,9 ms | 36,7 ms | 631,3 ms | 458,3 ms |

- Atualizar a lista ficou até 4 vezes mais rápido com muitos tokens.
- **Pintar ficou mais caro**, cerca de 4 vezes: a tela nova mostra três colunas de cards e um painel no lugar de uma tabela simples. O custo não cresce com a quantidade de tokens, porque só os cards visíveis são desenhados, e passar o mouse redesenha só o card.
- O ciclo de decisão roda a cada 30 segundos e varia de uma medição para outra. As regras são as mesmas.
- Depois de 300 trocas de tela, a memória gerenciada cresceu cerca de 0,3 MB e os recursos gráficos estabilizaram.

No Windows da verificação automática, uma máquina virtual sem placa de vídeo, a build 520 levou cerca de 2 ms para atualizar os dados e 33 ms para pintar com 100 tokens, e 20 ms e 51 ms com 1000 tokens. A 519 não foi medida no Windows.

## Capturas

Feitas pelo teste automático no Windows. **Todos os tokens, preços e operações das imagens são fictícios**, e cada imagem traz esse aviso. O programa publicado não contém esses dados.

**Pulse em cards**

![Pulse em cards](docs/interface/01-pulse.png)

**Pulse em tabela**

![Pulse em tabela](docs/interface/02-pulse-tabela.png)

**Investigador**

![Investigador](docs/interface/03-investigador.png)

**Portfólio**

![Portfólio](docs/interface/04-portfolio.png)

**Agente**

![Agente](docs/interface/05-agente.png)

**Laboratório**

![Laboratório](docs/interface/06-laboratorio.png)

**Limites e custos**

![Limites e custos](docs/interface/12-limites.png)

**Pulse em 1366×768**

![Pulse em 1366×768](docs/interface/18-pulse-1366.png)

**Pulse a 150%**

![Pulse a 150%](docs/interface/24-pulse-1920-150.png)

## Limitações

- Mudar a escala do Windows com o programa aberto, ou levar a janela para um monitor com outra escala, só ajusta o tamanho depois de reabrir.
- Só existem candles de 1 minuto, os que o agente já consulta. Outros intervalos não aparecem, porque seriam inventados.
- O gráfico marca entrada, alvo, stop e trailing só de posições abertas. O histórico antigo não guarda o preço de cada operação, então operações encerradas não são marcadas.
- A linha do tempo e os avisos valem para a sessão. O histórico permanente continua nos CSVs e no ZIP de diagnóstico.
- Uma imagem de token que não carrega vira iniciais.

## Não validado

- Uso prolongado com dados reais na interface nova. O teste de 72 horas precisa recomeçar nesta build.
- Monitores com escalas diferentes ao mesmo tempo, leitores de tela e Windows em modo de alto contraste.
- Leitura da aba do Pulse no Brave e consultas ao X, que dependem de programas e contas do usuário. O código delas não mudou.
