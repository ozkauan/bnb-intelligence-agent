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
