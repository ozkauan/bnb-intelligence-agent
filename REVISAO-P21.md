# P2.1 · interface e carteira do agente

Rascunho de 02/01/2027 sobre a versão 530 (1a28350). Exclusivamente Paper Mode. Sem mudança de versão, instalação ou migração das preferências.

## O que muda

| Área | Implementação | Limite conhecido |
|---|---|---|
| Pulse e Scanner | Mesmos componentes nos quatro filtros, com projeção de mercados em memória e seleção por rede e pool | Os sinais disponíveis variam. Não há fila de auditoria da BNB para outra rede |
| Investigador | Identificação do mercado, série de cotações e verificações disponíveis | A série externa não equivale aos candles da BNB |
| Narrativas | Temas e tokens com identificação de rede | A cobertura varia conforme a fonte |
| Portfólio | Curvas de realizado, distribuição, calendário, histórico, posições, cartões e exportação dos totais em USD | Há diferenças nos filtros e detalhes das fichas. Curvas requerem pelo menos dois instantes |
| Agente | Central, etapas observadas e limites. Controles identificados por rede e parada global | Funis distintos, sem equivalência completa por perfil |
| Laboratório | Comparação descritiva por coorte e período. Hipóteses e resultados separados | Faltam rastreabilidade completa por estudo e comprovação de cobertura dos modelos |
| Diagnósticos | Saúde das fontes, cobertura de preços e movimentos | Parte da telemetria ainda é específica da BNB |
| Configurações | Geral, abas individuais, atalhos, comparação e revisão opcional da coleta | O lote de observação cobre os observadores independentes da P1. As três chaves de análise P2 continuam globais |

## Verificação

- **Confirmado na base.** A troca de filtro ocultava as páginas do Pulse, Scanner e Configurações. Agora as três usam os controles originais. As seis outras têm adaptações para as redes novas. A paridade visual completa ainda está em revisão.
- **Confirmado na base.** O cabeçalho vinha de uma carteira BNB e o cartão consolidado contava carteiras antigas de outras redes. A soma usa apenas livros operacionais atuais. Mantém o caixa separado do patrimônio e o realizado do dia separado das posições. A posição anterior continua acessível fora do total. Um preço ausente não vale zero.
- **Confirmado na base.** Ligar uma operação mudava também o acompanhamento posterior. As preferências agora são independentes. O perfil de coleta depende de revisão e confirmação. Nenhum modelo, regra ou limite é promovido.
- **Exploração.** A comparação considera entradas no período por rede e coorte. Conta uma venda final por operação, separa recusas e mostra cobertura do preço após a saída. Grupos são descritivos e se sobrepõem. Histórico sem origem comparável não libera amostra. Não há evidência de transferência entre redes.
- **Local, Windows.** Compilação com o compilador do .NET Framework e execução direta dos grupos de interface, contas, telas P2 e cartões com dados fictícios. A comparação de decisões da BNB com a 530 deu arquivos idênticos durante o desenvolvimento. A verificação oficial do commit deve ser lida no CI. O servidor local da suíte completa não abriu por falta de acesso no ambiente de desenvolvimento.
- **Pendente.** Suíte completa, atualizador, avaliação visual e revisão independente do commit final. Faltam testes prolongados de custo de consultas, memória, teclado e atrasos, equivalência completa entre versões para Solana e Ethereum e injeção de falhas de persistência. Não recomendar publicação nesta etapa.

## Correção dos bloqueios CI (02/01/2027)

- O CI do head 14beb297 (run 53347422579) comprovou comparação BNB igual à main 530 e 84.076 linhas iguais com/sem estudos. A suíte 1/3 falhou em `contratos partes` (`8c8f6201c36f07bf` ainda não registrado), e 3/3 falhou em `Wallets521` (cabeçalho sobrescrevia campos da carteira exibida). 2/3 e compilação passaram.
- Cabeçalho: mantenha o contexto de exibição BNB legado/manual e dados do agente separados. Totais do agente permanecem por escopo, com uma carteira antiga fora da soma. Ajustes de rótulos e teste de conciliação com o rodapé.
- Histórico legado: movimentos das carteiras antigas BNB, Solana e Ethereum, painel de posições anteriores e CSV dos movimentos lidos. Preço desconhecido permanece ND; nenhum movimento altera o livro.
- Contrato: preservados os hashes históricos e as provas originais; a equivalência BNB de 530 para o novo fingerprint é sustentada pelo CI do código de decisão exato, que não foi alterado por esta correção. As provas de origem mais antiga são explicitamente compostas. Hash de estudos novo, sem misturar resultados.
- Pendente: estes ajustes e testes novos ainda precisam do CI Windows do commit final. O ambiente de revisão Linux não contém compilador/runtime WinForms. A paridade visual, equivalência completa das redes novas e validação do atualizador seguem abertas. Não publicar.

## Central e edição de limites multichain

- Reaproveita StatePanel, GaugePanel, Pipeline e Timeline da Central BNB no Agente das três seleções alternativas. O consolidado mostra mercados por rede, sem somar etapas de funis distintos, e o maior uso conhecido de cada limite, não a soma das margens. O resumo por rede e funil detalhado continuam acessíveis.
- Limites e custos e Etapas por perfil agora têm abas com valores efetivos e editores por rede; em Configurações há acesso aos perfis. A edição reutiliza DeskEdit/DeskLimits e DeskSave, com nova coorte apenas quando há regra diferente e sem tocar em outra rede. Mantém stop loss por posição, limites de perda e demais valores atuais. Não há um novo modo de desativar limites, nem parâmetros automaticamente ampliados.
- DeskSave rejeita uma regra de rede diferente antes de gravar, impede alteração de capital de um livro já iniciado e não grava nem limpa confirmações em uma edição sem mudança (exceto recuperação de regras ilegíveis). Testes de escopo, navegação e proteção de persistência adicionados.
- Pendente: compilação, suíte completa e capturas deste commit no Windows. A paridade completa de outras páginas, custos e comportamento das redes novas ainda requer validação.

- O comando `--capturas` inclui agora as 72 combinações de nove telas, quatro filtros e dois tamanhos/escalas (1920×1080 a 100%; 1366×768 a 125%) com dados fictícios, mais oito imagens das abas Limites e custos e Etapas por perfil. A geração/inspeção do artefato do head final ainda é pendente do Windows.
