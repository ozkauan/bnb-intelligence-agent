# Rodada P2: BNB, Solana e Ethereum ao mesmo tempo em Paper Mode

Atualizado em 02/01/2027. Relatório único da rodada, para a revisão. O detalhe de cada frente está no relatório dela. **Só Paper Mode.** A publicação, autorizada pelo Kauan em 02/01/2027, está em [REVISAO-530](REVISAO-530.md).

## Resumo

- **As três redes operam juntas em simulação.** A BNB continua no motor V7.4, com as mesmas carteiras e decisões. Solana e Ethereum têm um ciclo novo, um por rede, com carteira, custos, limites, coorte, arquivos e relatórios próprios.
- **As redes novas vêm desligadas**, e cada uma liga e desliga sozinha.
- **O documento completo da rodada chegou em 01/01/2027.** A versão anterior deste relatório dizia que as instruções originais não tinham chegado. Isso está corrigido: a seção 18 compara cada exigência com o código.
- **Nada aqui prova lucro.** A rodada entrega a operação e o registro. A resposta depende de semanas de amostra.
- **Seis horas seguidas com dados reais, sem interrupção.** A BNB fechou um ciclo e a Solana quatro, todos com perda pequena. A Ethereum viu 55 ativos e não comprou. Os motivos estão nas seções 6 e 19, e nenhuma regra foi afrouxada.
- **Os testes longos acharam dois defeitos que a suíte não mostrava.** Os dois foram corrigidos antes das seis horas.
- **A BNB não mudou:** decisões idênticas às da 529 em 84.076 linhas. A única mudança dentro do motor dela é uma opção nova, desligada.

## 1. Arquitetura

| Peça | BNB Chain | Solana e Ethereum |
|---|---|---|
| Motor | V7.4, sem mudança | Ciclo próprio, `NetTrader` (`src/303`), um objeto por rede |
| Scanner | O do motor | `NetScanner` (`src/262`), um por rede, com threads, cota e pausas próprias |
| Nós da cadeia | Os do motor, com a reserva do `src/201` | `NodeBoard` (`src/264`), vários operadores por rede, escolhidos por saúde |
| Segurança | A do motor | `src/281` na Solana e `src/282` na Ethereum |
| Regras | As da tela Agente | `NetRules` (`src/301`), valores por rede, gravados em arquivo |
| Contas de compra e venda | As do motor | `NetMath` (`src/301`), usadas também pelos estudos, sem cópia |
| Carteira | A atual, intacta | Um livro por rede (`src/302`), com assinatura encadeada e cópia |
| Telas | As atuais | As mesmas páginas, com a rede escolhida no alto (`src/306` e `src/307`) |

- **Isolamento.** O motor não lê nada do ciclo novo, e o ciclo novo não escreve nada do motor. Cada rede tem duas linhas de execução: uma só para as saídas, a cada 5 s, e outra para as compras.
- **Identidade.** Um ativo é rede, contrato, pool e DEX. Maiúsculas e minúsculas da Solana são mantidas. O mesmo endereço em duas redes são dois ativos.
- **Outra rede no futuro** entra como um scanner, uma auditoria, uma tabela de custos e uma linha de regras. Nenhuma quarta rede foi feita.

## 2. PRs e commits

Tudo está no [PR 66](https://github.com/ozkauan/bnb-intelligence-agent/pull/66), sobre a `main` em `fac4c51`, que já inclui os documentos da 529 (PR 61).

| Etapa | Commit | Situação |
|---|---|---|
| Primeira entrega | `9b24506` | Revisão independente achou nove defeitos |
| Correções | `a7af5e3` e `9a8ad76` | `9a8ad76` aprovado tecnicamente em 31/12/2026 |
| Documento completo | De `ff3cd90` a `9e3282f` | Revisão independente achou quatro defeitos pequenos e um risco |
| Correções e leitura dividida da Solana | `8102bd7` e `0f015ed` | `0f015ed` aprovado tecnicamente em 01/01/2027. O primeiro teste longo rodou com ele, por 2 h 33, e achou um defeito |
| Preço depois da venda | `b2a2ccb` e `a820ce6` | `a820ce6` aprovado tecnicamente em 01/01/2027. O segundo teste longo rodou com ele, por 2 h 31, e achou outro defeito |
| Espera do nó da Solana | `ce732e9` | **Aprovado tecnicamente** pelo revisor em 01/01/2027, na versão `5e468a1`. O teste de seis horas recomeçou do zero com esse código |
| Teste das saídas que falhava às vezes | `5e468a1` | Só teste. O programa é o mesmo de `ce732e9` |
| Resultado das seis horas | O topo do PR | Só documentos |

Os PRs 62, 64 e 65 entraram na branch do PR 66, e não na `main`. O PR 63, das hipóteses, foi encerrado sem merge próprio, porque o conteúdo dele já está no PR 66.

## 3. Matriz de equivalência com a 529

**Igual** quer dizer a mesma função. **Própria** quer dizer a mesma finalidade, com regra da rede. As diferenças têm motivo.

| Função da 529 | Solana | Ethereum | Diferença e teste |
|---|---|---|---|
| Descoberta contínua | Própria | Própria | Seções 4 e 5 |
| Perfis Conservador, Moderado e Agressivo | Igual | Própria | Liquidez e volume cinco vezes maiores na Ethereum. `p2 contrato limites` |
| Carteira única com o perfil mais cuidadoso | Igual | Igual | `p2 ciclo compra` |
| Carteiras separadas por perfil, para laboratório | Não tem | Não tem | Três carteiras por rede dividiriam uma amostra que já é pequena |
| Carteira manual, compra e venda pela pessoa | Não tem | Não tem | Na BNB ela também é separada das automáticas, que não aceitam ordem manual |
| Nota de oportunidade | Igual | Igual | Mesma fórmula |
| Setup Momentum | Igual | Igual | Gráfico de 12 minutos montado com as leituras do próprio pool |
| Setup New Pool | Igual | Igual | |
| Setup Migrated Four.meme | Não se aplica | Não se aplica | A Four.meme é da BNB. A compra na Solana já é só em pool migrado, e exige Momentum ou New Pool |
| Setup Narrativa | Só na tela | Só na tela | Liberaria compra sem alta no gráfico, com base em heurística não medida |
| Auditoria do contrato | Própria | Própria | Seção 6 |
| Confirmação com cotação nova, de 8 a 90 s | Igual | Igual | `p2 ciclo confirmacao` |
| Segundo preço de outra fonte | Própria | Própria | Preço das reservas lidas na cadeia, até 15% de diferença |
| Custo de ida e volta menor que o stop | Própria | Própria | Custos da rede. Seção 7 |
| Limites de posição, exposição, perda do dia, perdas seguidas e drawdown | Igual | Igual | `p2 ciclo limites` |
| Não repetir um ativo já operado | Igual | Igual | `p2 ciclo limites` |
| Monitoramento a cada 5 s | Igual | Igual | Linha de execução só das saídas |
| Stop líquido, prazo, queda de liquidez, alvo com metade e trailing | Igual | Igual | Mesma ordem. `p2 ciclo saidas` |
| Saída por alerta do contrato | Própria | Própria | Só com fato lido, nunca com fonte que falhou |
| Posição sem preço isolada e contada como perda nos limites | Própria | Própria | Depois de 30 min. Nada é vendido por valor inventado |
| F12 e pausa | Igual | Igual | Param as compras das três redes. As saídas seguem. `p2 ciclo janela` |
| Diário financeiro e recuperação | Própria | Própria | `p2 ciclo livro`, `p2 revisao` |
| Explicação da decisão e funil | Igual | Igual | Tela Investigador e tela Redes |
| Ficha e análise da operação | Igual | Igual | Um só formato para as três redes. `p2 analise` |
| Replay | Própria | Própria | As hipóteses refazem as saídas com os preços gravados. `p2 hipoteses ciclo` |
| Laboratório em Shadow | Própria | Própria | Hipóteses, controle de US$ 5 e tamanhos |
| Diagnóstico exportado | Igual | Igual | Uma pasta por rede no mesmo ZIP |
| Prontidão com 72 horas | Só contagem | Só contagem | Não existem limites aprovados para as redes novas |
| Notícias, X e J7 | Não tem | Não tem | São leituras de contexto da BNB, e não compram nada |

## 4. Fontes, autenticação e cotas

Todas as fontes são públicas, gratuitas e sem conta. Nenhuma chave existe no código.

| Rede | Fonte | Para quê | Teto do programa | Se falhar |
|---|---|---|---|---|
| Todas | DEX Screener | Descoberta e preço declarado | 60 por minuto, somando tudo, com lugares só das saídas | Posição segue pela cadeia nas redes novas. Na BNB não há segunda fonte |
| BNB | As do motor | As do motor | Sem mudança | Sem mudança |
| Solana | `api.mainnet-beta.solana.com`, `solana-rpc.publicnode.com`, `public.rpc.solanavibestation.com` | Reservas, segurança, migrações | 60, 40 e 20 por minuto | O próximo nó assume. Sem nenhum por um minuto, a rede não compra |
| Ethereum | `ethereum-rpc.publicnode.com`, `eth.drpc.org`, `rpc.flashbots.net` | Mercados criados, reservas, segurança | 60, 30 e 4 por minuto | Igual |
| Solana e Ethereum | Nó próprio, opcional | Vem primeiro | 60 por minuto | Os públicos assumem |
| Solana e Ethereum | GoPlus | Segurança declarada | Cota dividida com a BNB, com a BNB na frente | Dúvida, e não compra |
| Ethereum | Honeypot.is | Segunda opinião da venda | Cota dividida com a BNB | Opcional |

- **O nó próprio fica cifrado pelo Windows** para aquele usuário. O endereço não aparece em tela, registro, ZIP ou relatório: em todo lugar ele é "nó próprio".
- **A escolha é por saúde:** identidade da rede, atraso do bloco, pausa que cresce com variação e volta gradual. Um método recusado não pausa o nó inteiro.
- **A falha constante da Solana na 529 tinha uma causa só:** um pedido com duas buscas por dono no mesmo lote, que o nó público recusa em qualquer ritmo. Não era excesso de uso.
- **Os nós gratuitos não são iguais.** O segundo da Solana só aceita dez contas por pedido, e por isso a leitura é dividida, sem separar as três contas de um mesmo mercado. O terceiro da Solana não pôde ser provado: a conexão caiu em todas as tentativas feitas do ambiente de teste.
- **A telemetria tem uma linha por fonte**, com rede, operador e quem perguntou.

## 5. DEXs suportadas

"Completo" quer dizer descobrir, acompanhar e poder simular uma compra com prova na cadeia.

| Rede | DEX | Descoberta | Prova do preço | Suporte |
|---|---|---|---|---|
| BNB | PancakeSwap e Four.meme | Scanner do motor | As do motor | Completo, sem mudança |
| Solana | PumpSwap | Migrações lidas na rede e listas do DEX Screener | Reservas do pool | Completo |
| Solana | Pump.fun, curva | Listas | Nenhuma | Parcial. Espera a migração, sem compra na curva |
| Solana | Raydium, Meteora e Orca | Listas | Nenhuma | Parcial. Preço acompanhado, sem compra |
| Solana | Jupiter | Não é usado | Nenhuma | Sem suporte. É um agregador. Fica para a P2.1 |
| Ethereum | Uniswap V2 e V3 | Contratos que criam os mercados, e listas | Reservas do pool | Completo |
| Ethereum | Uniswap V4 | Contratos e listas | Estado do pool | Parcial. Com hook, não compra |
| Ethereum | SushiSwap, PancakeSwap e iguais | Listas | Reservas do pool | Parcial. Só aparece se for divulgado |
| Ethereum | Curve, Balancer e outras | Listas | Nenhuma | Parcial. Preço acompanhado, sem compra |

A mesma tabela aparece no programa, em Redes, e no relatório exportado. Nenhuma fonte gratuita mostra todos os tokens novos de uma rede.

## 6. Segurança por rede

Uma reprovação recusa, uma dúvida espera, e só tudo provado aprova. A Solana tem 12 verificações e a Ethereum 16. Cada resposta diz se é **comprovada** (lida na cadeia), **declarada** (dita por uma fonte), **inferida** ou **desconhecida**. A lista completa está no [relatório da segurança](REVISAO-P2-SEGURANCA.md#3-requisitos-do-documento-da-p2).

| Assunto | Solana | Ethereum |
|---|---|---|
| Emitir, congelar, pausar, trocar o código | Na cadeia | Na cadeia e pela GoPlus |
| Impostos, honeypot, listas, espera e limites por operação | Extensões do token, na cadeia | GoPlus, Honeypot.is e, no limite fixo, o contrato |
| Liquidez que alguém pode retirar | Na cadeia, 95% presa | Na cadeia, 95% presa, em V2, V3 e V4 |
| Concentração e carteiras com saldo igual | Lista completa de donos | Eventos do token, até 33 horas de idade |
| Mudou depois da primeira leitura | Oferta e imposto | Oferta, imposto, código e dono. Recomeça ao reabrir o programa |
| Bundles, snipers, insiders, criador e volume repetido | Experimentais. Não aprovam nem recusam | Experimentais. Não aprovam nem recusam |

- **Defeito achado e corrigido:** a primeira versão das regras não lia listas, espera nem limites que o dono controla na Ethereum. As regras agora são S2, e as amostras da S1 não se misturam.
- **Renúncia ou trava não bastam:** cada uma é só uma das 16 verificações.
- **Por que a Ethereum não compra:** em 17 mercados reais, 6 eram de um formato sem leitura, 3 davam poderes perigosos ao dono, e **os 8 que chegaram à liquidez reprovaram, porque o dono podia retirar tudo.** É um fato lido na cadeia, e a regra não foi afrouxada. Nas seis horas com dados reais, a maioria parou antes, nos filtros de mercado, e os dois auditados foram recusados. A contagem por filtro está na [seção 19](#19-dados-sintéticos-replays-e-rede-real).
- **Nenhum indicador experimental tem precisão medida.** Os do lançamento na Solana nunca foram vistos em um token real.

## 7. Custos e viabilidade por tamanho

O custo da rede é lido a cada cinco minutos, e a tabela é o piso. Sem leitura nos últimos 15 minutos não há compra.

| Exigência | Como entra | Base |
|---|---|---|
| Gas, base e prioridade | Ethereum: preço atual vezes o gas mediano de trocas reais. Solana: taxa por assinatura mais a prioridade lida | Lido na rede |
| Taxa do pool | Declarada pelo pool quando existe, ou pela tabela da DEX | Lida ou publicada |
| Taxa do token | A maior entre as fontes. Desconhecida, não compra | Auditoria |
| Conta de token na Solana | Depósito pago na compra e devolvido quando a posição fecha | Lido na rede |
| Autorização na Ethereum | Paga na primeira venda, proporcional ao gas | Premissa |
| Impacto e profundidade | Reservas reais. Dinheiro que saiu do pool não paga ninguém | Lido na cadeia |
| Desvio, latência e mudança de preço | 1% cobrado em cada lado, sempre. Duas cotações novas antes da compra, e a ordem se perde se o preço fugir mais de 1% | Premissa |
| Ordens que falham | Valor esperado: 30,2% das trocas na Solana e 8,5% na Ethereum | Medido em todas as carteiras, e não nas do programa |
| MEV | Um robô na frente só pode tirar o que a tolerância permite, e ela é cobrada inteira | Teste com 400 pools sorteados, `p2 contrato robos` |
| Sem rota, liquidez retirada, venda impossível | A posição fica sem preço, e a venda não acontece. Com bloqueio do contrato lido na cadeia, vale zero | `p2 ciclo saidas`, `p2 revisao drenado` |

**As falhas da Ethereum foram contadas em 01/01/2027:** 45 de 529 trocas por quatro roteadores da Uniswap, em 140 blocos públicos. No roteador da V2 foram 25 de 64. São todas as carteiras, inclusive robôs.

**Quanto custa comprar e vender na hora, por tamanho.** Mediana em mercados reais que passaram nos filtros, em 50 minutos de 01/01/2027. A conta é de antes da cobrança das ordens que falham na Ethereum, então o custo dela hoje é um pouco maior.

| Entrada | Solana, 4 mercados | Ethereum, 2 mercados |
|---|---|---|
| US$ 5 | 4,9% | 9,5% |
| US$ 10 | 4,9% | 6,3% |
| US$ 25 | 5,4% | 5,0% |
| US$ 50 | 6,3% | 5,3% |
| US$ 100 | 8,1% | 6,9% |
| US$ 250 | 13,2% | 11,9% |
| US$ 500 | 20,3% | 18,7% |

Com pouco dinheiro pesa a taxa fixa, e com muito pesa o impacto. **Seis mercados mostram que a medição funciona, e não qual tamanho usar.** Nenhum tamanho é recomendado. A BNB entra no mesmo estudo só com as compras que o motor fez.

## 8. Testes

| Verificação | Resultado |
|---|---|
| Decisões do motor contra a 529 | Idênticas, 84.076 linhas, no Linux e no Windows |
| Suíte completa no Windows, `5e468a1` | 383.730 verificações, sem falhas |
| Atualizador no Windows, `5e468a1` | 3.085 verificações, sem falhas. Inclui a passagem da 529 para esta versão, queda no meio da escrita e disco cheio |
| Suíte completa no Linux, `ce732e9` | 384.436 verificações, sem falhas |
| Tamanho do programa | 3,55 MB de código, 1,16 MB comprimido. O limite do atualizador instalado é 16 MiB |
| Telas | Conferidas em imagem a 1366 e 1920, uma por rede e no total |

Depois de `5e468a1` só documentos mudaram. O resultado do topo está no [PR 66](https://github.com/ozkauan/bnb-intelligence-agent/pull/66).

**Testes antigos que mudaram nesta etapa, com motivo:** `p2 controle reabrir` compara com tolerância, porque um número lido de volta do arquivo pode mudar no último dígito. `p0 conjunto` confere as quatro frentes do P0, e não conta mais relatórios, porque agora existe um a mais. `p2 seguranca natureza e filtros` falhava entre 22h e 24h UTC, porque o dia vira no meio dele e o programa grava um arquivo por dia. Agora ele lê os dois. `p1.1 saidas evidencias` falhou uma vez no Windows, e o revisor repetiu a falha em 3 de 80 vezes com o computador carregado. O registro da queda estava certo. O teste exigia que ele fosse o último, e às vezes a conferência do custo chegava depois. Agora ele exige a queda uma vez só, e o custo em seguida. Nenhum teste foi apagado ou pulado.

## 9. Recursos e armazenamento

Medidos nas seis horas com as três redes ligadas e dados reais, no Linux. O Windows ainda precisa ser medido no computador do Kauan.

| Medida | Resultado |
|---|---|
| Memória | 184 MB com 20 minutos, 251 MB com 4 horas e 265 MB no fim. Maior valor: 277 MB |
| Processador | 4,4% de um núcleo em média, 5,9% no pior momento |
| Maior espera da janela | 0,42 s |
| Disco | 94 MB em seis horas. São 5,4 MB das redes novas, 4,6 MB da análise nova da BNB, e o resto é registro que já existia. Boa parte ainda não tinha sido compactada, porque o programa compacta aos poucos |
| Limite de armazenamento | O Kauan define. Vale para a pasta inteira, com aviso antes |

A memória sobe devagar, perto de 10 MB por hora no fim do teste. Uma medição de 21 minutos, com os mesmos dados, mostrou o que mais ocupa: as leituras guardadas para o replay da BNB e os textos delas. Isso já existe na 529 e tem teto de 3.000 ciclos, perto de um dia neste ritmo. As leituras das redes novas também têm teto, por mercado. **Depois do teto a memória deve parar de subir, mas isso é conta, e não medida.** Falta ver um dia inteiro.

O uso do processador sobe porque dois arquivos da BNB crescem e são regravados inteiros, `shadow-v57.json` e a carteira. Já era assim na 529.

O ritmo do disco aparece em Redes, Análise, Relatórios, "Armazenamento", por rede.

## 10. Comparação com a build 529

| | 529 | P2 |
|---|---|---|
| Decisões do motor da BNB | Referência | Idênticas, 84.076 linhas de `--decisoes` |
| Carteira, regras e coorte da BNB | V7.4 | As mesmas |
| Solana e Ethereum | Só observação, desligada | Ciclo completo simulado, desligado de fábrica |
| Telas da BNB | ZIKAO | As mesmas, com a escolha da rede no alto |
| Consultas com tudo desligado | Referência | Nenhuma a mais |
| Opções novas do motor | `filas_saida`, `scanner_corrigido` | Mais `relogio_protegido`, também desligada |

O hash da parte "decisão" mudou, porque alguns arquivos dela ganharam telas e a opção desligada. A prova de que as decisões não mudaram está registrada em `src/40`. Assim, a amostra da BNB continua na mesma coorte.

Com as redes desligadas, o que muda para quem só usa a BNB: o registro da volta do relógio, as fontes em linhas separadas na telemetria e, com limite de armazenamento de 2 GB ou mais, a conta da pasta inteira.

## 11. Limitações conhecidas

- **Nós públicos e gratuitos**, sem garantia. Seis horas não dizem como se comportam em dias. **Na Solana, só um nó gratuito lista os donos de um token.** Quando ele recusa, as compras esperam minutos. Um nó próprio resolve.
- **Ethereum:** só pools da Uniswap, e tokens com até cerca de 33 horas, porque o nó gratuito não entrega eventos mais antigos. **É possível que fique dias sem comprar.**
- **V4:** todos os pools dividem um contrato, e a cadeia não prova que um deles ficou vazio.
- **DEX Screener:** recusou duas vezes com HTTP 429 no primeiro teste longo, com cerca de 20 consultas por minuto, e nenhuma nas seis horas. Com `filas_saida` desligada, uma recusa dessas deixa a BNB sem preço por cerca de um minuto, como já acontece na 529.
- **BNB:** o preço continua com a granularidade do DEX Screener, de 30 s ou mais. Mudar isso é mudar o motor.
- **Ordens simuladas:** as falhas e a demora entram como valor esperado. O programa não simula uma ordem que fica presa nem a disputa por um bloco.
- **Queda muito rápida:** a venda simulada recebe o preço do pool menos 1%. Uma venda real poderia exigir mais tolerância, ou falhar.
- **Carteiras relacionadas:** só ligações demonstradas. O mesmo dono em carteiras com saldos diferentes não é detectado.
- **Sem limites de prontidão** aprovados para Solana e Ethereum. A tela só mostra a contagem.

## 12. O que ainda não foi validado

- O computador do Kauan. Nada foi instalado nele.
- Dias seguidos com as três redes ligadas.
- Qualquer vantagem estatística, em qualquer rede.
- Os limites novos da Ethereum e as premissas da auditoria, que foram escolhidos por raciocínio e não por dados.
- Um ciclo completo da Ethereum pelas regras de verdade.


## 13. Capturas da interface

As imagens ficam fora do repositório, na pasta do projeto (`rodada-p2/capturas`), e são feitas com dados inventados. São nove páginas para cada rede e para o total, a 1366 e a 1920 de largura, mais a tela Redes, a análise de uma operação, o controle e os tamanhos.

## 14. Ativação gradual

Só depois de a versão ser autorizada, publicada e instalada. Cada passo pode parar no anterior.

1. **Abra o programa e não ligue nada.** Confira saldo, posições e histórico da BNB, e espere um dia. As redes novas ficam desligadas.
2. **Ligue só a Solana**, na tela Redes ou na tela Agente com a Solana escolhida. Em 15 minutos, a tela Diagnósticos deve mostrar a rede respondendo. Espere um dia.
3. **Ligue a Ethereum.** Poucas compras são esperadas, e dias sem nenhuma são normais.
4. **Ligue `hipoteses`**, se quiser os estudos. Eles não consultam nada e não mudam regras.
5. Depois de uma semana, exporte o diagnóstico. Leia cada rede separada.

`filas_saida`, `scanner_corrigido` e `relogio_protegido` mudam o motor da BNB. Cada um precisa de uma decisão própria e abre outra amostra.

## 15. Reversão

- **Parar na hora:** F12, ou o botão da rede. As posições abertas seguem até a saída.
- **Voltar de versão:** `Restaurar-versao.cmd` devolve a 529. A carteira da BNB é a mesma nas duas, porque a P2 não muda o formato dela. A 529 ignora a pasta `redes-paper`, e as posições das redes novas ficam paradas no livro, sem venda, até a P2 voltar.
- **Antes do merge:** basta não mesclar o PR 66. Nada foi publicado.

## 16. Pendências para a revisão independente do ChatGPT

O Kauan passou essa revisão ao Claude em 31/12/2026. Ela é feita em outra conversa, que não escreveu este código. Se o ChatGPT voltar a revisar, estes são os pontos em que uma segunda opinião vale mais:

1. Os limites da Ethereum, proporcionais à entrada, e os de market cap e idade, que continuam os da BNB sem prova própria.
2. As premissas da auditoria: 95% da liquidez presa, oito carteiras iguais, taxa do pool até 5%.
3. O modelo de falhas e de MEV, que é esperado e não simula uma ordem por vez.
4. A opção `relogio_protegido`, a única mudança dentro do motor da BNB, desligada.

## 17. Achados do diagnóstico da 529

Os números das operações do Kauan não entram aqui, porque o repositório é público. Os testes usam valores inventados do mesmo formato.

| Achado | Resultado | Evidência | Impacto | Mudança e teste | Limite |
|---|---|---|---|---|---|
| O stop que vendeu bem abaixo dele atrasou na execução | **Refutado** | No registro, a decisão e a venda estão na mesma passagem. A primeira leitura abaixo do stop já tinha o preço da venda | Nenhum defeito de execução | Nenhuma na BNB. Nas redes novas, cada saída grava a última leitura, a primeira violação, a decisão e a venda (`p2 saidas redes tempos`) | Uma operação |
| O preço da BNB só muda a cada 30 s ou mais | **Confirmado** | A fonte devolve a mesma resposta guardada por endereço. Ninguém vê o que acontece no meio | Uma queda rápida passa direto pelo stop | Ler as reservas da BNB na cadeia resolveria, e é mudança do motor. Fica para decisão separada | As redes novas já leem a cadeia a cada 10 s |
| Um 429 no scanner cala as saídas da BNB | **Confirmado** na configuração padrão | `p1 cotacoes pausa compartilhada`, `p1.1 saidas desligadas` | A posição fica sem preço durante a pausa | Resolvido atrás de `filas_saida`, desligada. Nas redes novas não acontece (`p2 scanner cota`) | Nenhum 429 do DEX Screener foi visto no uso real |
| O relógio que volta 10 minutos atrasa as saídas da BNB | **Confirmado** | 485 s sem vender, e 640 s com uma pausa junto | A posição fica sem proteção até a hora antiga | `relogio_protegido`, desligada: vende na primeira passagem. `p2 saidas bnb relogio` | O prazo da posição ainda segue a data da compra |
| Saída parcial seguida de prazo conta a parcial duas vezes | **Refutado** | `p2 saidas bnb parcial` e `p2 analise conciliacao`, com valores inventados | Nenhum | Nenhuma | |
| A Solana falhava porque o programa perguntava demais | **Refutado** | O nó recusava um lote com duas buscas por dono, em qualquer ritmo | A observação da Solana nunca lia a cadeia | A pergunta saiu. Um método recusado não pausa mais o nó. `p2 scanner nos` | |
| Uma rede sem o primeiro nó continua funcionando | **Confirmado** depois da mudança | 24 h simuladas com o primeiro nó recusando tudo: 26 a 27 tentativas nele, e nenhuma posição sem preço | | Troca por saúde, com volta gradual. `p2 scanner nos 24 horas` | Simulação |
| A linha "Notícias (RSS)" da telemetria somava outras fontes | **Confirmado** | O nó da Solana e o DEX Screener dos estudos caíam nela | Números de saúde errados na tela | Uma linha por fonte. As horas antigas dizem o que somavam | O passado não pode ser separado |
| A recusa −32602 do nó da BNB era erro do programa | **Refutado** | O bloco pedido ainda não tinha chegado àquele nó | Aparecia como erro de parâmetros | Categoria própria. A repetição não mudou | |
| Casas decimais erradas em mercados do PumpSwap | **Refutado** | A reserva virtual ficava fora da conta | Aviso falso | O scanner soma a reserva | O estudo antigo `rede_solana` ainda compara sem ela |
| As listas de divulgação bastam para achar tokens novos da Solana | **Refutado** | As migrações da Pump.fun lidas na rede trazem mercados que nunca foram divulgados | Amostra só de projetos divulgados | `src/265`, lido nos mesmos nós gratuitos | Só os mercados que a Pump.fun cria |

## 18. Exigência por exigência

**Pronto** quer dizer feito e testado. **Parcial** diz o que falta. **P2.1** fica fora da primeira entrega. As exigências das frentes B, C, D e E têm a tabela completa no relatório de cada uma.

| Exigência | Situação | Onde | Teste | O que falta |
|---|---|---|---|---|
| **Seção 1.** BNB intacta | Pronto | Nada mudou no motor | `--decisoes`, `p2 ciclo redes` | |
| Solana US$ 300, 5, 15 e 10 | Pronto | `src/301` | `p2 ciclo carteiras` | |
| Ethereum US$ 1.500, 25, 75 e 50, em carteira nova | Pronto | `src/301`, pasta `ethereum-1500` | `p2 ciclo carteiras`, `carteira anterior` | |
| Carteira anterior preservada, sem aporte virar lucro | Pronto | `src/304` | `p2 ciclo carteira anterior` | |
| Controle de US$ 5 em Shadow, com os mesmos candidatos | Pronto | `src/295` a `297` | `p2 controle` | Amostra |
| **2.1.** Vários nós por rede, escolha por saúde, 429 e nó próprio | Pronto | `src/264`, `src/151` | `p2 scanner nos` | |
| 24 h com o primeiro nó recusando tudo | Pronto | | `p2 scanner nos 24 horas` | |
| Rede degradada não compra e mostra a causa | Pronto | `src/303`, `src/307` | `p2 ciclo nos degradados` | |
| **2.2.** Telemetria e bloco indisponível | Pronto | `src/72`, `src/01` | Relatório do scanner | |
| **2.3.** Saídas, cotações e relógio | Pronto | Seção 17 | `p2 saidas` | Três mudanças do motor da BNB esperam decisão |
| **2.4.** Cobertura e integridade dos preços | Parcial | `src/262`, `src/265` | Relatório do scanner | Nenhuma fonte gratuita cobre todos os tokens novos |
| **2.5.** Relatórios por período | Pronto | `src/273` a `277` | `p2 analise` | Dias de uso |
| Hipóteses em Shadow | P2.1, pronto | `src/290` a `294` | `p2 hipoteses` | Amostra |
| **A.** Arquitetura por rede | Pronto | Seção 1 | `p2 conjunto`, `p2 ciclo redes` | |
| Identidade, maiúsculas da Solana e ativos iguais em duas redes | Pronto | `AssetKey` | `p1 redes identidade`, `p2 ciclo redes` | |
| Estratégias configuráveis por rede | Pronto | Tela Redes, Regras e Limites | `p2 contrato limites` | |
| **B.** Descoberta e suporte por DEX | Parcial | Seção 5 | `p2 scanner` | Só as DEXs da seção 5 |
| **C** e **D.** Segurança por rede | Parcial | Seção 6 | `p2 seguranca` | Origem do ETH sem fonte gratuita. Hook da V4 sem leitura. Lançamento na Solana só com curva de até 5.000 transações |
| **E.** Custos por rede | Pronto | Seção 7 | `p2 contrato contas`, `falhas`, `robos` | Falhas e MEV são valores esperados |
| Recusar sem evidência, e nenhuma venda fictícia | Pronto | `NetMath.Pool` | `p2 ciclo recusas`, `p2 revisao drenado` | |
| Limite de compra do contrato | Pronto | `SafetyVerdict.MostTokens` | `p2 ciclo limite do contrato` | |
| Tamanhos de US$ 5 a 500 | P2.1, pronto | `src/298` | `p2 tamanhos` | Amostra |
| **F.** Ciclo equivalente ao da BNB | Pronto | Seção 3 | `p2 ciclo`, `p2 conjunto` | |
| Configurações próprias, sem copiar os limites da BNB | Pronto | [STRATEGIES](docs/memoria/STRATEGIES.md#limites-por-rede) | `p2 contrato limites` | Market cap e idade continuam os da BNB, sem prova própria |
| **G.** Escolha da rede nas telas | Pronto | `src/306`, `src/307` | `p2 telas` | Prontidão das redes novas só tem contagem |
| Saldo, resultado, exposição, drawdown e custos por rede e no total | Pronto | `NetSum` | `p2 telas contas` | |
| Soma dos capitais nunca como crescimento | Pronto | O total mostra só resultado | `p2 telas contas` | |
| Dólar e moeda da rede | Pronto | Tela Portfólio | `p2 telas redes` | |
| Auto Paper independente | Pronto | Uma chave por rede | `p2 telas redes` | |
| **H.** Dados de aprendizado por rede, e 5 GB | Pronto | `src/277`, `src/278` | `p2 analise aprendizado`, `espaco` | Amostra para qualquer modelo |
| **I.** Cotas globais e por rede, e reserva das saídas | Pronto | `src/201`, `src/264` | `p2 scanner cota`, `isolamento` | |
| Sem operação repetida, e recuperação depois de queda | Pronto | `src/302` | `p2 ciclo livro`, `p2 revisao` | |
| Posições seguidas com a rede desligada | Pronto | Consulta sempre ligada | `p2 ciclo janela` | |
| F12 | Pronto | `src/304` | `p2 ciclo janela` | |
| Memória, processador e disco | Parcial | Seção 9 | `Testes.exe --rede-real` | Dias de uso |
| **16 a 18.** Atualização da 529, 16 MiB e nada do futuro | Pronto | | Grupos do atualizador, `p2 hipoteses sem futuro` | |

## 19. Dados sintéticos, replays e rede real

São três coisas diferentes, e o relatório nunca as soma:

| Tipo | O que é | O que prova |
|---|---|---|
| Sintético | Os testes da suíte. Mercados e falhas inventados | Que a conta e a reação estão certas |
| Replay | Preços gravados refeitos com outra saída, nas hipóteses | Nada sozinho. Gera perguntas para o Shadow |
| Rede real | O programa inteiro, com os sites públicos e as regras de verdade | Que funciona. O resultado ainda é amostra pequena |

**Rodadas com a rede real e as regras de verdade:**

| Rodada | Solana | Ethereum |
|---|---|---|
| 31/12/2026, 40 min | Uma compra e uma venda | Nada passou no mercado |
| 01/01/2027, 50 min, hipóteses | Uma compra, aberta no fim | Dois mercados chegaram à segurança e foram recusados |
| 01/01/2027, 27 min, ensaio do conjunto | Uma compra, aberta no fim. O nó 1 limitou três vezes, e o nó 2 assumiu | 13 mercados, nenhum passou nos filtros |
| 01/01/2027, 25 min, conjunto | Nenhuma compra | Nada passou no mercado |
| 01/01/2027, 2 h 33, primeiro teste longo | Dois ciclos completos, os dois no stop: −US$ 1,0577 e −US$ 1,2750 | 29 mercados, nenhum passou nos filtros |
| 01/01/2027, 2 h 31, segundo teste longo | 13 confirmações, nenhuma compra. O nó principal ficou de fora boa parte do tempo | Nada passou no mercado |
| **Seis horas, 01 e 02/01/2027** | Quatro ciclos completos, os quatro no stop: −US$ 4,2591 | 55 ativos, nenhuma compra |

### As seis horas, com as três redes ao mesmo tempo

De 23h03 a 05h04, horário de Brasília, 6 h 01 seguidas, com o programa de `ce732e9` inteiro, os sites públicos e as regras de verdade. Não houve queda, falha de gravação ou rede parada. Os dois testes anteriores foram interrompidos de propósito, porque cada um achou um defeito, e as seis horas recomeçaram do zero.

| | BNB | Solana | Ethereum |
|---|---|---|---|
| Ciclos completos | 1 | 4 | 0 |
| Resultado simulado | −US$ 1,0403 | −US$ 4,2591 | US$ 0 |
| Caixa no fim | US$ 298,9597 | US$ 295,7409 | US$ 1.500 |
| Posições no fim | 0 | 0 | 0 |

As quatro vendas da Solana, com a conta refeita à mão: 300 − 4 × 5 + 3,8855 + 3,9870 + 3,8956 + 3,9728 = 295,7409.

| Venda da Solana | Recebido | Resultado | Última leitura antes do stop | Da leitura que violou até a venda |
|---|---|---|---|---|
| 23h32 | 3,8855 | −1,1145 | −17,0%, 11 s antes | 3,7 s |
| 00h09 | 3,9870 | −1,0130 | −18,9%, 10 s antes | 3,7 s |
| 01h04 | 3,8956 | −1,1044 | −19,2%, 10 s antes | 2,2 s |
| 01h49 | 3,9728 | −1,0272 | +7,1%, 10 s antes | 2,6 s |

- **Cada stop saiu na primeira leitura abaixo dele**, com o preço lido na cadeia. Na última, o preço caiu de +7% para −21% em dez segundos.
- **Depois da terceira perda seguida no dia a Solana parou de comprar sozinha**, às 01h49. É a regra de risco. A primeira venda foi no dia anterior, e por isso não contou. O scanner e as auditorias seguiram.
- **O preço depois da venda chegou em todos os prazos que venceram**, 5, 15, 30 e 60 minutos nas cinco vendas e 4 horas nas três que já tinham essa idade. Era o primeiro defeito achado.
- **Três das quatro vendas da Solana subiram mais de 40% em 15 minutos**, e uma hora depois só uma seguia acima do preço da venda. Na BNB o preço continuou caindo, −75% em quatro horas. São cinco casos, e não dizem se o stop está certo.

**Onde cada ativo parou, contado uma vez:**

| | Solana | Ethereum |
|---|---|---|
| Ativos diferentes | 215 | 55 |
| Só sem preço | 0 | 4 |
| Com preço, sem 12 minutos de gráfico | 60 | 11 |
| Recusado no mercado | 111 | 38 |
| Auditado e não aprovado | 36 | 2 |
| Passou no mercado e na auditoria | 8 | 0 |

**Por que a Ethereum não comprou.** Dos 38 recusados no mercado, nenhum tinha um motivo só. Os mais comuns, na melhor tentativa de cada ativo: oportunidade abaixo de 35 (42, contando os sem gráfico), liquidez abaixo de US$ 15.000 (33), variação ou negócios de 5 minutos não informados (30), volume de 5 minutos não informado (29), pool antigo (25) e market cap acima de US$ 1 milhão (23). Os dois que chegaram à auditoria foram recusados: em um, o dono pode bloquear carteiras, e no outro parte da liquidez pode ser retirada. Nenhum limite foi mudado por causa disso.

**Por que a Solana não comprou mais.** Dos 36 auditados e não aprovados, 21 foram recusados, a maioria por transações no mesmo bloco, e 15 ficaram sem prova, quase sempre sobre quem está atrás do criador ou por limite do nó. Dúvida não compra.

**Saúde das fontes em seis horas:**

| Fonte | Consultas | Recusas 429 | Outras falhas | Maior silêncio |
|---|---|---|---|---|
| DEX Screener, tudo | 12.965 | 0 | 13 | 17 s no motor da BNB |
| Nó 1 da Solana | 2.884 | 56 | 26 | 6 min 12 s |
| Nó 2 da Solana | 1.554 | 5 | 18 | |
| Nó 3 da Solana | 13 | 0 | 13 | Nunca respondeu deste ambiente |
| Nó 1 da Ethereum | 1.161 | 0 | 0 | 1 min 02 s |
| Nó da BNB | 830 | 0 | 0 | |
| GoPlus, três redes | 572 | 0 | 0 | |
| GeckoTerminal, só BNB | 242 pela rede | 58 | 0 | 8 min |

O nó 1 da Solana recusou 2% das consultas e voltou sempre em minutos. Antes da correção ele ficava até uma hora de fora. O DEX Screener ficou em 36 consultas por minuto em média, com pico de 43, e não recusou nenhuma. A GeckoTerminal divide a cota com outros programas do mesmo endereço da nuvem.

**A operação da Solana usou só dados reais e as regras de verdade.** Foi o primeiro ciclo completo assim, em 31/12/2026:

| Passo | O que ficou registrado |
|---|---|
| Entrada | Momentum, oportunidade 39 (o mínimo é 35), auditoria aprovada duas vezes, a segunda logo antes da compra. US$ 5 |
| Posição | 7 min 27 s, com o preço lido na cadeia. Melhor resultado líquido: −0,5%. Pior: −20,1% |
| Saída | Stop de 20%. US$ 3,9965 recebidos, resultado de **−US$ 1,0035** |
| Conta refeita à mão | 3,9777 brutos − 0,1020 de custos + 0,1209 do depósito devolvido = 3,9965. O caixa ficou em 298,9965 |
| Análise pós-operação | Entrada, extremos, custos e venda gravados. O julgamento da saída espera o preço de 1 h depois, e o teste terminou antes |

Uma operação com prejuízo não prova nada sobre a estratégia, nem para um lado nem para o outro.

## 20. Defeitos da primeira etapa, até `9a8ad76`

Todos em código novo desta rodada. Nenhum chegou a uma versão publicada.

| Defeito | Situação | Causa e impacto | Correção e teste |
|---|---|---|---|
| As duas fontes da confirmação podiam ser a mesma | Confirmado, corrigido | Um mercado em confirmação já tem preço pela cadeia, e a segunda pergunta ia à cadeia também. A compra esperava e expirava | A segunda fonte é escolhida pela origem. `p2 conjunto ciclo` |
| Uma compra em espera parava o scanner daquela rede | Confirmado **só com os sites reais**, corrigido | Cada confirmação pedia a cotação outra vez, a cada poucos segundos, e um mercado parado voltava para a espera sem fim. Isso gastou a cota: em minutos, 84 de 85 mercados ficaram sem preço atual | A espera usa a leitura da cadeia feita com as posições, sem pedido próprio, e o que expira descansa dois minutos. `p2 ciclo confirmacao` e `compra` |
| A recusa da auditoria sumia do registro | Confirmado, corrigido | Uma recusa anterior por dado que faltava calava as seguintes por 30 minutos | A auditoria é sempre registrada, e dado que falta virou espera. `p2 conjunto recusa` |
| Uma consulta à rede nascia ligada | Confirmado, corrigido | O preço depois da venda começaria sozinho ao atualizar | Nasce desligada e liga junto com as redes. `p0 contrato opcoes e telas` |
| A autorização da Ethereum não acompanhava o gas | Confirmado, corrigido | Custo fixo da tabela, baixo demais com gas alto | Sobe na mesma proporção. `p2 contrato contas` |
| A tela das hipóteses lia uma lista enquanto ela era gravada | Confirmado, corrigido | Falha ocasional na aba | `p2 hipoteses leitura` |

Três testes antigos mudaram, com motivo: a análise pós-operação, passiva, vem ligada junto com a coleta. O pacote de diagnóstico passa a levar as operações dela. E as fontes da auditoria não são nós.

### Revisão independente do commit `9b24506`

Outra conversa do Claude, que não escreveu este código, revisou o conjunto e achou nove pontos. **Todos procedem e foram corrigidos.** Nenhum deixava comprar um token sem auditoria aprovada. Cada teste falha em `9b24506` e passa agora. Os grupos se chamam `p2 revisao`.

| Defeito | Causa e impacto | Correção | Teste |
|---|---|---|---|
| Venda calculada com liquidez que já tinha saído | Sem o nó da cadeia, a profundidade antiga valia por até 10 min. Com US$ 1 declarado, uma venda recebia US$ 4,78 | Uma cotação declarada mais nova limita o que o pool paga, na conta e no registro | `drenado` |
| Uma recusa passageira do disco parava as compras até reabrir | A falha só era limpa por uma posição aberta | O livro é tentado de novo a cada passagem. Enquanto falha, continua bloqueado | `disco` |
| Pico da carteira maior que o real depois da venda parcial | A metade vendida era contada duas vezes por alguns segundos, e a pausa por perda chegava antes da hora | O resto é recalculado na mesma hora | `pico` |
| Posição isolada fora dos relatórios, e livro crescendo 1 MB por dia | O relatório só via operações fechadas | O relatório mostra a posição isolada e a perda presumida ao lado do resultado, sem somar. Marca igual não é regravada | `isolada` |
| O preço depois da venda se perdia ao reabrir ou sem vaga | O pedido só existia na memória, e os recusados ocupavam os lugares | O livro retoma os vendidos das últimas 24 h. Eles têm lugar garantido e são perguntados primeiro | `reabrir`, `vagas` |
| Um recusado gastava a vaga da auditoria | A resposta repetida da memória contava como auditoria. Um contrato bom esperou 272 s | Só uma auditoria de verdade gasta vaga. O limite por passagem é o mesmo | `fila` |
| Relógio do Windows voltando 10 min atrasava a saída em 634 s sem o nó | A cotação nova parecia mais velha que a guardada | O scanner percebe a volta pelo contador e acerta as horas guardadas | `relogio` |
| Livro de zero byte deixava a carteira ilegível para sempre | Queda de energia na criação | Só esse caso, sem cópia e sem evidência anterior, começa de novo | `vazio` |
| O bloqueio depois de um dano podia se perder | A linha era gravada depois da recuperação, e uma recusa do disco a perdia | **Confirmado.** O bloqueio entra na mesma gravação da recuperação | `bloqueio` |

Um décimo ponto apareceu na suíte do Windows em `a7af5e3`, e existia antes da revisão. A análise só guardava o primeiro preço visto se ele viesse **antes** da compra. O relógio do Windows anda em passos de cerca de 16 ms, e a cotação e a compra podem ficar com a mesma hora. Aí o primeiro preço se perdia, só no registro da análise. Agora a mesma hora vale. O teste `p2 analise janela` força o empate: falha em `a7af5e3` e passa agora.

Nenhum parâmetro, limite ou critério mudou, e nenhum teste antigo mudou o que confere. No PumpSwap, a venda com pouca liquidez dá um pouco mais que a conta feita só com o saldo declarado (US$ 0,48 contra 0,43, com US$ 0,50 no lado que paga). A diferença é a reserva virtual desse formato, reduzida na mesma proporção.

### Terceira revisão independente, do commit `9e3282f`

A mesma conversa que fez as duas primeiras revisou tudo o que mudou depois de `9a8ad76`. Achou quatro defeitos, **todos de impacto baixo**, e um risco. Os cinco foram corrigidos.

| Defeito | Causa e impacto | Correção | Teste |
|---|---|---|---|
| Carteira que não pôde ser lida aparecia com o saldo de fábrica e custos zero | O dado desconhecido virava número, na tela e no relatório | Saldo, custos, exposição e contagens ficam desconhecidos até o livro ser lido | `p2 revisao carteira nao lida` |
| O limite por operação do contrato era comparado com o valor depois do imposto | Com imposto de 5%, uma compra um pouco acima do limite passava | Vale o que sai do pool, antes do imposto | `p2 revisao limite com imposto` |
| "Custos pagos" somava a perda inteira de um token que ninguém pode vender | Os US$ 25 perdidos apareciam como custo. O resultado estava certo | A perda fica só no resultado | `p2 revisao custo bloqueada` |
| O caminho da pasta aparecia em dois relatórios quando o livro estava ilegível | No Windows, ele traz o nome do usuário. Não ia no ZIP | A mensagem diz só a pasta do programa | `p2 revisao caminho` |
| Risco: uma só resposta vazia da rede zerava uma posição da Ethereum | Um nó com defeito bastaria para contar perda total | Um segundo nó precisa dizer o mesmo. Sem ele, fica a dúvida | `p2 seguranca posicao` |

### Achados nos testes longos com dados reais

| Defeito | Causa e impacto | Correção | Teste |
|---|---|---|---|
| O preço depois da venda quase nunca chegava | Confirmado **só com o scanner cheio**. Com 150 mercados, a cota da rede no DEX Screener acaba a cada minuto, e o vendido pedia com a prioridade mais baixa. Na primeira venda, 15 e 30 min depois ficaram sem cotação. Nenhuma compra, saída ou conta usa esse preço, só a análise | O vendido é pedido antes do scanner, uma vez por minuto na primeira hora e quinze. Os recusados seguem com a sobra | `p2 revisao vendido com fila`: nenhuma leitura em 65 min no código antigo, e pelo menos 55 no novo |
| O nó principal da Solana ficava até uma hora de fora | Confirmado. O nó público recusa às vezes e pede 10 segundos. O programa dobrava a espera a cada recusa, até uma hora, enquanto o nó respondia 80 de 80 consultas avulsas. Só ele lista os donos de um token, então as auditorias esperavam: em duas horas, 2 ativos aprovados e 17 em espera. Seguro, mas a Solana parava de comprar | Quando um nó diz o prazo, a espera vai de um a cinco minutos, e nunca é menor que a pedida. DEX Screener e GeckoTerminal seguem com a espera longa | `p2 scanner nos metodo` |

As duas correções foram confirmadas com dados reais nas seis horas seguintes. Ver a seção 19.
