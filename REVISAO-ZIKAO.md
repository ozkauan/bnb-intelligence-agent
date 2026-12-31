# Interface ZIKAO

31/12/2026. [PR 59](https://github.com/ozkauan/bnb-intelligence-agent/pull/59), em rascunho, sobre o PR 47 (P1.1). Paper Mode. **Nada foi mesclado, publicado ou instalado. Não há número de versão novo: o 528 que aparece nas telas vem da base.** O agente instalado não foi aberto e nenhum dado do usuário foi lido.

Este é o relatório único para a revisão independente. Ele separa o que foi verificado, o que foi simulado e o que não foi testado (seção 8).

**Segunda entrega.** A primeira revisão independente, feita por outro Claude em `6331550`, não aprovou e apontou sete pontos. Os sete foram confirmados e corrigidos aqui (seção 6).

## 1. Resumo

- **As dez telas do programa seguem o protótipo ZIKAO 69**, no próprio programa do Windows: mesma tecnologia, sem dependência nova, sem navegador embutido.
- **A logo Vigília 06 é o arquivo entregue, sem alteração.** Um teste confere o SHA-256 e a proporção.
- **Decisões idênticas:** 84.076 linhas iguais às da base, então a coorte e a observação acumulada continuam.
- **Nenhuma função saiu.** A lista de botões, chaves, campos, tabelas e abas das duas versões foi extraída do programa em execução e comparada (seção 4).
- **F12 continua imediato.** O protótipo mostra uma confirmação. O código manda, e o F12 desliga scanner, compras e saídas na hora, em qualquer tela.
- **Acréscimo de segurança:** uma faixa vermelha avisa, em todas as telas, quando há posição aberta sem monitoramento.

| | |
|---|---|
| Base | `4560645`, branch `claude/project-thread-0xb81h` (PR 47) |
| Branch | `claude/project-thread-73dmo5` |
| Commit do código | `4af21fb`. O commit entregue é o seguinte, só com documentos e sem o fluxo temporário de capturas |
| Código alterado | 33 arquivos de `src/`, 4 deles novos (`51-UiMarca`, `64-JanelaInferior`, `66-UiNarrativas`, `67-UiConfiguracoes`) |

## 2. O que mudou por tela

| Tela | Mudança |
|---|---|
| Estrutura comum | Cabeçalho com a logo, cinco telas à vista e o resto em Mais. Barra própria em cada tela. Rodapé com scanner, compras, saídas, filtro, carteira e fontes. Painel recolhível com Decisões e Posições, em qualquer tela. Faixa de aviso quando os preços param de chegar. Título e ícone da janela |
| Pulse | Cartões de 116 px com avatar redondo e anel da curva. Três listas lado a lado, tabela e um só botão Exibição |
| Scanner | É a tela Descobrir, com outro nome na etiqueta. A chave interna não mudou |
| Investigador | Cabeçalho do token, candles com VWAP e níveis, seis abas de evidência, painel lateral sem repetir o cabeçalho |
| Portfólio | Patrimônio em destaque, curva que alterna com o PnL, calendário e desempenho, listas embaixo. Nove abas |
| Agente | Estado, limites, contagens, quatro comandos com o efeito escrito, chaves, fluxo do ciclo e linha do tempo |
| Narrativas | Temas, detalhe do tema e tokens ligados. Seis outras abas |
| Laboratório | Faixa de números e gráficos com o tamanho da amostra. Treze abas |
| Replay | Divisão 70/30, tabela, três quadros e quatro gráficos, com o que o replay já calculava |
| Diagnósticos | Faixa de saúde, tabela de fontes com o estado, oito abas, exportações na barra |
| Configurações | Grupos com explicação em cada linha. Tudo o que havia, mais a aba Atalhos |

## 3. Pontos que o pacote mandou conferir

| Ponto | Conclusão | Evidência |
|---|---|---|
| F12 | Preservado. Sem janela no meio, também com o cursor em um campo. Desliga scanner, Auto Paper e saídas, cancela pendências, não fecha posição | `Emergency` não foi tocada. Teste nas dez telas |
| Pausar agente | Desliga scanner e Auto Paper e mantém as saídas como estavam | Teste com as saídas ligadas e desligadas |
| Pausar entradas | Desliga o Auto Paper, **liga** as saídas e não mexe no scanner | Teste com o scanner ligado e desligado |
| Abertura | Auto Paper começa desligado | Teste em pasta vazia |
| Posições sem monitoramento | Faixa vermelha com a contagem e o botão Religar saídas, que liga só as saídas | Teste e captura `zikao-11` |
| Fonte com falha no rodapé | Sempre aparece. Sem espaço, saem nesta ordem: latência, horário, nome completo, versão, fontes que respondem, filtro e carteira. Se nem os nomes curtos das que falham couberem, um aviso diz quantas são | Teste com as 32 combinações de fontes com falha, em quatro larguras, a 100% e 125%, e captura `zikao-13` |
| Preços atrasados | Faixa amarela depois de 2 minutos sem resposta válida de preço do DEX Screener, com a hora da última leitura. Só conta enquanto o programa está pedindo preço: com tudo pausado, preço antigo não é falha. A faixa vermelha das posições sem monitoramento tem prioridade | Teste e capturas `zikao-14` e `zikao-19` |
| Filtro "Todos" no rodapé | É o preset da primeira lista visível do Pulse, e abre o menu de presets dela | Código `PresetMenu` |
| Reta final | Já existe no código como lista selecionável. Mantida | Menu de listas |
| Homônimos | A escolha é pelo contrato e continua a mesma nas atualizações | Teste com três tokens de mesmo nome |
| Clicar não compra | Clicar em toda a lista não muda saldo, posição ou fila | Teste |
| Outras redes | A consulta cobre BNB, Ethereum, **Base** e Solana, só leitura. O protótipo deixou a Base de fora; o código manda e ela ficou | Scanner, Outras redes |
| Bundle e insider | Aparecem com `~` na frente e com a explicação. Sem dado, `ND` | Pulse e painel do token |
| PnL e cartão | Fórmulas, unidades, privacidade e a faixa `PAPER MODE` iguais em imagem, vídeo e com valores ocultos | Testes 524 do cartão |

## 4. Matriz de funções

Como foi feita: o programa da base e o novo foram abertos com os mesmos dados fictícios, e cada tela teve seus controles listados por código. São 280 itens na base e 299 na nova. Toda diferença está abaixo. O que não aparece aqui está igual.

| Função da base | Agora | Teste |
|---|---|---|
| Pulse: botões Colunas, Normal (densidade) e Métricas | Menu Exibição, com Densidade, Colunas visíveis e Métricas dos cartões | Navegação e contrato de telas |
| Pulse: Cards, Painel, Atualizar | Cartões, Painel do token e Atualizar agora (ícones com texto de ajuda) | Idem |
| Scanner: Colunas | Menu Exibição | Idem |
| Narrativas: tabela de temas | Lista de temas com os mesmos oito dados. O clique no líder abre o token | Capturas `zikao-06` |
| Diagnósticos: tabela de fontes | A mesma, com a coluna Estado a mais | Capturas `zikao-09` |
| Rodapé: Eventos e Posições, que levavam ao Agente e ao Portfólio | Decisões e Posições abrem e fecham o painel no pé da janela (Ctrl+J), recolhido de fábrica. São as mesmas listas do Agente e do Portfólio, só para leitura. Posições agora soma todas as carteiras, e antes só as que o agente opera. A venda continua só no Portfólio | Capturas `zikao-15` e `zikao-16` |
| Painel do token abaixo de 1.500 px | Abre por cima das listas, abaixo da barra da tela, e as colunas não encolhem. Clicar em um token o abre, e Esc ou o X o fecham. De 1.500 px em diante fica ao lado | Teste em 1080, 1366, 1499 e 1920 px, e captura `zikao-17` |
| Configurações: lista Tamanho dos cards | Três opções lado a lado | Capturas `zikao-10` |
| Configurações: Documentação da Axiom e do DEX Screener | Linha Documentação das fontes, dois botões | Idem |
| Configurações: demais botões | Mesmos comandos, em linhas: Abrir, Ver, Conferir, Escolher, Limpar, Restaurar | Idem |

| Tela | Comandos que continuam | Destino |
|---|---|---|
| Todas | Busca Ctrl+K, filtro Ctrl+F, Ctrl+1 a Ctrl+4, Ctrl+J (novo), Esc, F12, avisos, carteira, modo do agente | Cabeçalho, rodapé e teclado |
| Pulse e Scanner | 18 filtros numéricos, contrato, estados, estrutura, presets P1 a P3, ordem, congelar, ocultar, favoritar, acompanhar | Cabeçalho da lista e menu do token |
| Investigador | Consultar, Candles, Transferências, Market cap, Ajustar, Expandir, Atualizar evidências, dados manuais | Barra e abas |
| Portfólio | Ordem manual, vender 50% e tudo, investigar, compartilhar, integridade, quatro exportações, período, motor e estratégia | Barra e nove abas |
| Agente | Iniciar, pausar agente, só pesquisar, pausar entradas, F12, limites, prazos, cenários, valores rápidos | Central e Limites e custos |
| Narrativas | RSS e radar, analisar textos, consultar X, conectar e desconectar J7 | Abas |
| Laboratório | Seguir carteira, comparar, exportar CSV e base, seis abas de experimentos | Barra e abas |
| Replay | Executar 70/30, testar falhas, exportar capturas | Barra |
| Diagnósticos | Exportar completo e novidades, copiar resumo, mais opções, histórico, auditoria, prontidão | Barra e oito abas |
| Configurações | Opções de interface, atualizações, atualizador, pasta, estudos e experimentos, todos no mesmo estado de fábrica | Interface e Atalhos |

### Os 47 itens a confirmar do inventário

| # | Item | Resposta do código |
|---|---|---|
| 1 | Rede BNB Chain no cabeçalho | Era só uma etiqueta, sem ação. Agora fica no título de cada tela |
| 2 | "Todos" no rodapé | Preset da primeira lista visível, com menu |
| 3 | 18 filtros | Mercado: market cap, liquidez, volume, idade, transações, variação, compras, vendas. Segurança: top holders, desenvolvedor, maior imposto, LP bloqueada, concentração por bloco. Inteligência: oportunidade, risco, narrativa, cobertura, transferências. Mais contrato, estados e estrutura |
| 4 | Menu de três pontos | Lista exibida, ordem, congelar, limpar filtros, métricas, ocultar coluna |
| 5 | Valor em destaque | Não é uma preferência. O market cap é fixo, e o usuário escolhe as outras métricas |
| 6 | Ícones de olho e caixas | Insiders e Mesmo bloco, sempre como indício |
| 7 | Reta final | Existe e continua |
| 8 | Scanner em cartões | Não existe no código: a tela é uma tabela. Não foi criado |
| 9 | Outras redes | Quatro redes, só leitura |
| 10 a 14 | Abas do Investigador | Sinais (relatório), Holders (tipo, endereço, quantidade, detalhe), Dados manuais (bundle, insider, narrativa), Origem (valor recebido e usado, fonte, coleta, validade, conflito entre fontes), Risco e cadeia (indicador, natureza, fonte, cobertura, confiança) |
| 15 a 20 | Abas do Portfólio | Custos (componente, compra, venda), Resultados (recortes), Fichas (lista e ficha), Encerradas, Desempenho (grupos com amostra), Calendário (dia ao lado) |
| 21 | Temas do cartão | Escuro, Dourado, Azul e Claro, todos mantidos. ZIKAO entrou como o padrão de quem nunca escolheu um |
| 22 | Logo no cartão | Não havia. Agora entra o arquivo original, só sobre bloco escuro |
| 23 | Comandos do agente | Seção 3 |
| 24 | Limites por perfil, prazos, cenários | Mesmas janelas, em Limites e custos e em Configurações |
| 25 | Etapas por perfil | Tabela de perfil por etapa |
| 26 a 31 | Abas de Narrativas | Notícias, Textos e X, Social, Contas e eventos, Desempenho social, Conexão J7: mesmas tabelas e comandos |
| 32 a 41 | Abas do Laboratório | Observações, Validação, Carteiras observadas, Faixas de MC, Critérios, Estratégias, Evolução, Tamanho da entrada, Filtros, Segurança e dados: mesmas tabelas |
| 42 a 47 | Abas de Diagnósticos | Bloqueios, Telemetria, Registros, Estabilidade, Automáticos, Histórico: mesmas tabelas, e a P1.1 acrescentou Prontidão, mantida |

## 5. Diferenças em relação ao protótipo

**O código mandou:** F12 sem confirmação; a Base em Outras redes; a lista Reta final; três densidades; 13 abas no Laboratório e 8 em Diagnósticos; o texto de Pausar mostra o estado real das saídas.

**Não foi criado, porque não há função ou dado por trás:** Scanner em cartões, botão de ocultar valores no Portfólio, linha do tempo por token no Replay, horário e alcance das publicações em Narrativas, tempos de gráfico além de 1 minuto, coluna Perfil na linha do tempo do agente. Botão assim seria decorativo, o que o pacote proíbe.

**Correção da primeira versão deste relatório:** ela dizia que o painel inferior não tinha dado por trás. Estava errado. As decisões da sessão e as posições das carteiras já existiam no programa, e o painel foi criado. Ela também não dizia que o painel do token encolhia as colunas em telas pequenas, ao contrário do protótipo. Agora ele abre por cima.

**Escolhas técnicas:** o painel do token por cima começa abaixo da barra da tela, para não cobrir os botões dela, entre eles o que fecha o painel. A fonte é a Segoe UI, porque a Geist teria de ser distribuída junto. Os ícones são os mesmos traçados Lucide que o programa já usava. As pastas, o executável, as chaves e o protocolo mantêm o nome antigo.

## 6. Defeitos achados e corrigidos nesta rodada

| Defeito | Situação | Causa e correção |
|---|---|---|
| No calendário a 125%, `-0.50` aparecia como `0.50` | Confirmado e corrigido | O texto era cortado à esquerda. Agora o mês inteiro encolhe, perde uma casa e, por fim, fica só o sinal. O valor exato está no texto de ajuda |
| Tabela do Histórico com 78 px em 1080×640 | Confirmado e corrigido | A barra da tela quebrava em duas linhas. Dois botões viram ícone na janela estreita |
| Tabela do Portfólio sem uma linha inteira a 125% | Confirmado e corrigido | Altura mínima maior, com rolagem |
| Barras de rolagem sem necessidade no Windows | Confirmado e corrigido | Uma barra pedia a outra. A rolagem só é ligada quando falta espaço |
| Estado do token cortado ("Aguar…") no Pulse estreito a 125% | Confirmado e corrigido | As notas ocupavam o lugar. Agora o estado vem inteiro, e a nota que não couber fica no texto de ajuda do estado e no painel |
| Gráfico do Investigador com 60 px em 1366×768 a 125% | Confirmado e corrigido | A tela ganhou altura mínima, com rolagem |
| "Market cap" coberto por "Ajustar" a 125% | Confirmado e corrigido | O botão da direita encurta quando falta espaço |
| Dica branca do Windows nas tabelas, que ficava na tela depois de trocar de página | Confirmado e corrigido | A tabela usava a dica do sistema. Agora usa a do programa, que some com a troca e mostra o texto inteiro quando ele não cabe na célula |
| Nome da fonte cortado em Diagnósticos a 125% ("DEX Scre…") | Confirmado e corrigido | As primeiras colunas de Diagnósticos e do Replay têm largura mínima |

Os nove acima apareceram nas capturas ou nos testes da primeira entrega. Os sete abaixo vieram da revisão independente:

| Ponto da revisão | Situação | Correção |
|---|---|---|
| Fonte com falha sumia do rodapé em 1366×768 a 125% | Confirmado e corrigido | O rodapé desenhava na ordem até acabar o espaço. Agora mede antes e tira primeiro o que importa menos |
| Sem aviso de DEX Screener atrasado | Confirmado e corrigido | Faixa amarela com a hora do último preço |
| Painel inferior ausente, com o dado disponível | Confirmado e corrigido | `src/64-JanelaInferior.cs` |
| Painel do token encolhia as colunas do Pulse | Confirmado e corrigido | Por cima abaixo de 1.500 px |
| Fontes de Diagnósticos fora da vista em 1366×768 | Confirmado e corrigido | As cinco cabem, e as que falham vêm primeiro |
| "Posição sem preço" e "pendência em zero" só no texto de ajuda do Portfólio | Confirmado e corrigido | Escrito ao lado de Patrimônio, em amarelo |
| A prova em `src/40` não citava o `emergency=false` de `src/22` | Confirmado e corrigido | O texto da prova explica. `emergency` só escolhe o texto do estado do agente: nenhuma regra a lê |

Durante a correção apareceram mais três, também corrigidos: o Esc não fechava o painel do token quando o foco tinha ficado em um campo escondido; e, só no Windows, uma página que passava a rolar para baixo ganhava também uma barra horizontal sem uso; e, também só no Windows, a faixa amarela aparecia acima da vermelha. Este último foi pego por um teste novo, em `0a922d8`: o Windows troca a ordem dos controles quando um deles aparece depois de a janela abrir. As faixas e o rodapé passaram a ter ordem fixa, sem depender disso. Nenhum destes defeitos saiu desta branch.

## 7. Resultados

| Verificação | Linux, código desta entrega | Windows |
|---|---|---|
| Compilação e autoteste | Passou (`mcs`) | `csc.exe` do .NET Framework, no commit entregue |
| Suíte completa | 365.241 verificações. Um grupo falhou com a máquina carregada e passou nas três vezes seguintes, sozinho (abaixo) | Resultado do commit entregue na descrição do PR 59 |
| Grupo `interface` (era de 12.356 verificações na base) | 22.075, 0 falhas | 21.395, 0 falhas, em `4af21fb` |
| Decisões com e sem os estudos ligados | Não rodou | Incluído na suíte |
| Comparação de decisões com a base | 84.076 linhas idênticas | Comparação com a `main` (build 528) |

A primeira entrega, `6331550`, passou no Windows com 363.165 verificações e 0 falhas. A suíte completa, as decisões e as capturas desta entrega são de `4af21fb`.

**Desempenho**, medido na primeira entrega, mesma máquina Linux, base → ZIKAO, em milissegundos:

| Tokens | Atualizar listas | Pintar | Ciclo de avaliação |
|---|---|---|---|
| 10 | 1,8 → 1,9 | 26,7 → 24,2 | 37,2 → 36,6 |
| 100 | 5,7 → 5,7 | 44,4 → 32,2 | 94,4 → 94,0 |
| 500 | 23,7 → 23,5 | 42,2 → 31,7 | 328,3 → 319,0 |
| 1000 | 45,8 → 44,9 | 42,1 → 32,5 | 636,2 → 630,8 |

Pinta um pouco mais rápido porque cabem 24 cartões na tela em vez de 30. Em 300 trocas de tela, a memória gerenciada foi de 877 para 1.017 KB e os recursos gráficos ficaram estáveis (119 → 119 na base, 91 → 94 aqui).

No Windows, base e ZIKAO rodaram em máquinas diferentes do GitHub, então a comparação é só de ordem de grandeza. Com 1000 tokens: listas 18,3 → 24,3 ms, pintura 54,9 → 58,7 ms, ciclo 448,6 → 499,7 ms. Em 300 trocas de tela, a memória foi de 683 para 724 KB e o cache de recursos gráficos encheu nas duas (96 → 147 na base, 67 → 140 aqui).

**Três falhas ao longo da rodada, para constar:**

- `interface` falhou no Windows em `b8e4b5a`: "rodapé sem sobrepor a tela em 1920×1080". Era o teste. O Windows corta a janela maior que o monitor da máquina de teste, e `ClientSize` responde o tamanho pedido. O teste passou a usar `MoveWindow`, como os outros testes de tamanho, e confere o tamanho obtido.
- `interface` falhou no Windows em `0a922d8`: a faixa amarela acima da vermelha. Era defeito do programa, e só acontecia no Windows (seção 6).
- `p1.1 scanner mesmas regras` falhou duas vezes no Linux, com cinco processos de teste em quatro núcleos: "cada token a mais tem o motivo escrito: 2" na última. Sozinho passa sempre, na base e aqui, e nunca falhou no Windows. A causa provável é o relógio real dentro da simulação, mas não foi provada. Este PR não toca o scanner nem esse teste.

## 8. O que foi verificado, simulado e não testado

**Verificado:** comandos e seus efeitos, F12 nas dez telas, pausas, navegação, foco, telas vazias, replay sem histórico, exportação, decisões, e as dez telas abertas em janela real no Windows em 1366×768 e 1920×1080, com 100% e 125% lidos do sistema.

**Simulado:** todos os tokens, preços, carteiras e operações são fictícios, em pasta temporária. As telas de 1366×768 e 1920×1080 dos testes de layout usam a escala definida pelo teste. As capturas `janela-*` usam a escala lida do Windows.

**Não testado:** as fontes reais e a rede; um dia de uso com dados reais; o computador do Kauan; telas com escala diferente em cada monitor, porque o programa lê a escala uma vez, ao abrir; leitor de tela; o vídeo do cartão com a logo além dos testes que já existiam.

## 9. Pendências

1. **Ícone fixado na barra de tarefas.** Com o programa aberto, a janela já mostra o ícone ZIKAO. O atalho fixado e o ícone do executável instalado são criados fora da interface e continuam os antigos. Trocar exige mexer no atualizador e no atalho, em outra entrega, com autorização.
2. **Atualizador.** O código tem 2,87 MB depois de reunido (0,93 MB compactado), cerca de 131 KB a mais que a base, e o limite do atualizador novo é 16 MiB. Passa de 2 MiB, como a base já passava, então só chega a quem trocou o atualizador em Configurações.
3. **Ordem.** Este PR só pode seguir depois do PR 47. Se a base mudar, a comparação de decisões e a suíte precisam rodar de novo.

## 10. Como desfazer

- **Antes de publicar:** fechar o PR 59. A P1.1 não depende dele.
- **Depois de publicada, se um dia for:** reverter o commit único da interface. Motor, carteiras, histórico e configurações do agente não têm formato novo.
- **Preferências:** `interface-v1.json` continua na versão 1. A única diferença é o tema do cartão: a versão anterior não conhece o nome ZIKAO e volta ao padrão dela.
- **Coorte:** `src/40-Compatibilidade.cs` registra que 19, 22 e 23 mudaram só na montagem da janela, com a prova das decisões, então avançar para esta interface mantém a coorte. Voltar para uma versão anterior já instalada abre a coorte dela, porque ela não conhece a prova mais nova. O tempo acumulado continua guardado. É o mesmo limite da P1.1.

## 11. Para a revisão independente

Sugestão de ordem: `Emergency`, `PauseAgent` e `PauseEntries` em `src/42` e `src/23`; `tests/InterfaceZikao.cs`; a tabela da seção 4 contra as capturas; o diff de `src/19`, `22` e `23`, os únicos arquivos da parte de decisão que mudaram.

```
Testes.exe --so "interface"
Testes.exe --decisoes saida.txt
Testes.exe --capturas pasta zikao-
Testes.exe --janela pasta
```
