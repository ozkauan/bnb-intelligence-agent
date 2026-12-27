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
| Aba NARRATIVAS, RSS, textos, X | Narrativas (Temas, Notícias, Textos e X) |
| Aba PAPER TRADING, "Simular compra", "Vender 50%", "Vender tudo" | Portfólio (Visão geral, Histórico, Ordem manual) |
| Taxas, saídas, risco e custos, limites e filtros | Agente › Limites e custos |
| "Limites por perfil", "Prazos por setup" | Agente › Limites e custos, e Configurações |
| Aba AGENTE AUTO, "Só pesquisar", "Pausar só entradas", "Parar agente", F12 | Agente › Central e menu do estado no cabeçalho |
| Aba PERFIS / FUNIL | Agente › Perfis e funil, e o fluxo na Central |
| Aba LABORATORIO, "Faixas de MC", CSVs | Laboratório (Resultados, Observações, Faixas de MC) e Exportar CSV |
| Aba PESQUISA PRO, validação, carteiras observadas, shadow | Laboratório (Validação, Carteiras observadas, Oportunidades rejeitadas) |
| Candles e mapa de transferências da PESQUISA PRO | Investigador |
| Aba REPLAY / TESTES, "Testar falhas", "Exportar capturas" | Replay |
| Abas DIAGNOSTICOS e LOGS, ZIP completo | Diagnósticos (Fontes, Bloqueios, Telemetria, Registros) |
| "Abrir pasta de dados", atualizações, documentação | Configurações |

## O que é novo

- Três colunas independentes no Pulse, com busca, filtros, ordem, três presets, congelar, ocultar e largura ajustável.
- Painel lateral com a decisão do agente, regra por regra: atendida (✓), reprovada (✕) ou sem dado (?).
- Funil com a ordem real do motor e os motivos que pararam os tokens em cada etapa.
- Uso dos limites de risco, com as mesmas contas que o motor usa para bloquear.
- Linha do tempo só com eventos que aconteceram na sessão.
- Favoritar, acompanhar e ocultar tokens. São listas pessoais: **ocultar não impede o agente de avaliar nem de comprar no paper.**
- Imagem e links do token vindos do DEX Screener. São declarados pelo projeto e não foram verificados.
- Atalhos: Ctrl+K, Ctrl+F, Ctrl+1 a 4, setas, Enter, Esc e F12.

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

@@PERF@@

## Capturas

Feitas pelo teste automático no Windows. **Todos os tokens, preços e operações das imagens são fictícios**, e cada imagem traz esse aviso. O programa publicado não contém esses dados.

@@SHOTS@@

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
