# Scanner simultâneo da Solana e da Ethereum

Rodada P2, frente B, 31/12/2026, com as correções de 01/01/2027 na seção 6. **Desligado de fábrica, só Paper Mode.** Sem merge, publicação ou número de build. A BNB Chain continua no scanner do motor V7.4, que não foi alterado.

## 1. Conclusão

- **As duas redes novas procuram mercados ao mesmo tempo que a BNB**, cada uma com threads, cota, pausas e arquivos próprios. O scanner não compra nem vende: entrega mercados e preços ao ciclo.
- **A parada de uma rede não para a outra, nem as saídas de nenhuma das duas.** Provado com falhas simuladas: 10 minutos de queda, HTTP 429 ou resposta inválida, e o preço das posições nunca passou de 12 s.
- **Funcionou na rede real, por pouco tempo.** Duas rodadas curtas em 31/12/2026 e uma de 25 minutos em 01/01/2027, sem nenhuma recusa das fontes das redes novas. A troca de nó foi provada contra o segundo nó real, com a recusa do primeiro provocada pelo teste.
- **Nada aqui mede lucro.** É a coleta de dados.

## 2. Hipóteses e defeitos

| Item | Situação | Evidência | Causa ou decisão |
|---|---|---|---|
| Uma rede parada prejudica a outra ou as saídas | **Refutado** na simulação | `p2 scanner isolamento` e `linhas`: três tipos de falha em cada rede, e uma thread presa de verdade | Duas threads por rede, e cota separada |
| Um 429 dado ao scanner cala as saídas | **Refutado** nas redes novas | `p2 scanner cota` | As saídas têm lugares reservados e pausa própria. O `Retry-After` dado a elas é obedecido. Sem prazo, esperam no máximo 30 s |
| As listas do DEX Screener bastam para a Ethereum | **Refutado** na amostra | 26 de 30 perfis eram da Solana e nenhum da Ethereum | A Ethereum também lê os mercados criados na Uniswap V2, V3 e V4 |
| Saldo dividido por saldo dá o preço no PumpSwap | **Refutado** | Em pools reais, 0,79 a 0,94 do preço declarado. Com a reserva virtual, 0,99 a 1,01 | A reserva virtual fica na conta do pool e entra na conta. O saldo real é informado à parte |
| O DEX Screener serve como fonte única de uma saída | **Refutado** | Ele guarda cada resposta por 30 s e continua mostrando a última troca de um pool esvaziado | A posição usa as reservas da cadeia, a cada 10 s, depois que elas concordam uma vez com o preço declarado |
| Um mercado pedido uma vez ficava na memória e gastava cota | **Confirmado**, corrigido antes da entrega | `p2 scanner confirmar` | A renovação da cotação contava como uso. Agora ele sai cinco minutos depois do último pedido |
| Sem liquidez ativa em V3 ou V4, a profundidade antiga seguia com o preço declarado | **Confirmado**, corrigido antes da entrega | `p2 scanner posicoes` | A profundidade passa a zero, e a venda fica sem conta em vez de ter um valor inventado |

## 3. Como funciona

| Parte | O que faz |
|---|---|
| Descoberta | Cinco listas do DEX Screener, pedidas uma vez para as duas redes. Na Ethereum, também os contratos que criam os mercados. Na Solana, também as migrações da Pump.fun, lidas na rede |
| Cotação | 30 tokens por consulta. Mercado novo a cada 40 s, os outros a cada 60 a 70 s. Até 150 mercados por rede |
| Preço atual | Até 90 s para um candidato. Em posição, 30 s pela cadeia e 45 s pelo DEX Screener. Mais velho que isso não é preço |
| Antes da compra | Cotação nova do mercado exato e segunda fonte pela cadeia, com profundidade, saldo real e taxa quando o pool a declara |
| Posições | Cadeia a cada 10 s e DEX Screener a cada 15 s, uma sem esperar a outra. Vale também com a rede desligada para compras |
| Leitura duvidosa | Parada, salto sem confirmação, casas decimais trocadas ou cadeia afastada mais de 15% por 2 min não vira preço, e o motivo aparece |
| Pool vazio | Volta sem preço, com saldo real zero e a hora da leitura. Falha de leitura nunca volta assim |

Mudou em arquivos existentes: a cota (`src/201`) ganhou os lugares das saídas, e sem posição ela se comporta como antes. O primeiro nó da Ethereum passou a ser `ethereum-rpc.publicnode.com`, e o da Solana, `api.mainnet-beta.solana.com`. Isso vale também para a observação da P1, desligada.

## 4. O que foi conferido

| Verificação | Resultado |
|---|---|
| Rede real, primeira rodada, 270 s, antes dos últimos ajustes | 175 respostas, todas HTTP 200. Seis posições de teste, 40 leituras de cada, nenhuma sem preço |
| Rede real, segunda rodada, com o código final | Cerca de 140 s válidos e 68 respostas, todas HTTP 200. Solana com 82 mercados, 65 com preço atual. Ethereum com 17 mercados, 4 com preço atual. A segunda fonte ficou a até 3,2% da primeira. **O fim da rodada não vale:** o intermediário de teste foi desligado antes da hora |
| Testes novos, no Mono | 11 grupos `p2 scanner`, 253 verificações, nenhuma falha |
| Grupos vizinhos, no Mono | Ciclo e contratos da P2, redes e contratos da P1, conjunto da P1 e saídas da P1.1: 1.211 verificações, nenhuma falha |
| Suíte no Windows, `--decisoes` e marca do estudo em `src/40` | **Não rodados aqui.** Ficam com a integração |

Dois testes da P1 mudaram porque o nó mudou. A troca de nó agora é provada até o terceiro. A regra "nenhum nó das redes é um nó do agente" passou a comparar o endereço exato da BNB Chain, já que o da Ethereum é do mesmo provedor.

## 5. Limites

- **V4:** todos os pools dividem um contrato, e a cadeia não prova que um deles ficou vazio. O saldo real usa o último valor declarado.
- **Taxa:** só V3 e V4 sem gancho declaram a sua. Em V2 e PumpSwap vale a tabela de custos.
- **Só uma fonte de preço** nos mercados que não são Uniswap nem PumpSwap, como a curva da Pump.fun. O ciclo não compra neles.
- **Solana:** mercados novos da Raydium, da Meteora e da Orca só aparecem quando são divulgados. Os da Pump.fun aparecem sempre que um nó responde.
- **O limite do DEX Screener para as rotas de preço não é publicado.** O programa supõe 60 por minuto, somando tudo. Outro programa no mesmo endereço de internet fica fora da conta.
- **Os nós são públicos e gratuitos**, sem garantia. Faltam dias de uso real para saber quanto aguentam.

## 6. Correções de 01/01/2027 (itens 2.1, 2.2 e 2.4 do escopo definitivo e frente B)

O diagnóstico da build 529 é privado. Aqui ficam só as conclusões e o que foi conferido em dados públicos.

### Achados

| Item | Situação | Evidência | Impacto | Correção e teste |
|---|---|---|---|---|
| O 429 da Solana vinha do excesso de consultas | **Refutado** | O nó recusou com a cota quase inteira livre. Uma busca sozinha responde 200; duas no mesmo lote, 429 em qualquer ritmo. Reproduzido fora do computador do usuário | A mesma pergunta era feita de novo depois de cada pausa, e a rede nunca voltava | Próxima linha |
| A causa é um lote com duas buscas `getTokenAccountsByOwner`, e a pausa valia para o nó inteiro | **Confirmado** | A resposta diz "Too many requests for a specific RPC call" | Nenhuma casa decimal, custo desconhecido | A leitura usa `getMultipleAccounts`, e a pausa de um método é só dele. `p2 scanner nos metodo`, `p1 redes` |
| A telemetria omitia tentativas | **Refutado** | O número de tentativas é o que a espera crescente prevê | Nenhum | Nenhuma |
| Bloqueio próprio do endereço de internet do usuário | **Inconclusivo**, e não é preciso para explicar o defeito | O endereço usado pela build 529 não é alcançável daqui | | Outros nós entram sozinhos |
| O aviso de casas decimais apontava erro de unidade | **Refutado** | Todos os casos são pools da PumpSwap. O preço fica acima do saldo por causa da reserva virtual, igual nos pools reais conferidos | Podia esconder o preço de uma posição em queda | `src/153`. O aviso continua nos outros formatos. `p2 scanner unidades` |
| Notícias (RSS) somavam o que não era notícia | **Confirmado** | Tudo que não era fonte do agente caía ali, com falhas e com acertos | A saúde das notícias e a dos estudos ficavam erradas | `src/72`: uma linha por fonte, com rede, operador e quem perguntou. A soma das linhas é a do arquivo. `p2 scanner contagem`, com notícias pelo mesmo caminho do programa |
| A recusa -32602 da BNB era erro de parâmetros | **Refutado** | A mensagem diz que o bloco pedido ainda não existia. Todas se resolveram na primeira repetição | Só a contagem | Categoria "bloco ainda indisponível". Um -32602 sem essa explicação continua erro de parâmetros. `524 revisao respostas das fontes` |
| Blocos não lidos viravam ausência de vendas | **Refutado** | A repetição pede a mesma janela fechada, sem lacuna nem repetição. Se todas falham, a leitura fica desconhecida | Nenhum | Nenhuma mudança na leitura da BNB |
| Divulgado sem preço é perda de cobertura | **Refutado** na maior parte | Numa amostra pública, a maioria já tinha liquidez e quase todo o resto ainda estava na curva | Um token na curva ocupava vaga e depois ficava uma hora fora | Ele espera fora da fila, e a migração o traz de volta. `p2 scanner migracoes` |
| O atraso de descoberta era do scanner | **Confirmado em parte** | A lista traz projetos antigos junto com novos, e a mediana os misturava. Para os novos, a lista é tardia por natureza | Mercado novo visto tarde | Leitura das migrações na rede, e medidas separadas para o que foi criado com o scanner ligado |
| A fila da observação da P1 enche e deixa mercados de fora | **Confirmado**, sem mudança | Cada mercado fica 24 h de propósito, para medir o que acontece depois. Tirar antes quebraria a amostra | Só a amostra da observação | O scanner da P2 é outro: 150 vagas, e o mais pobre sai quando falta lugar |
| O segundo nó da Solana substitui o primeiro em tudo | **Refutado** na rede real | Ele recusa mais de 10 contas por pergunta, com HTTP 403. O scanner pedia até 91. Foram 14 recusas em 37 perguntas, e o nó acabou em espera | Com o primeiro nó parado, as reservas de quatro ou mais mercados não eram lidas | A leitura se divide, sempre com as três contas de um mercado juntas. Se falta uma parte, a leitura inteira falha. Recusa de uma pergunta não derruba mais o nó. `p2 scanner nos contas`, e a rodada abaixo |
| Com a cota cheia, uma lista nova passava na frente da cotação | **Confirmado** na simulação | Até 5% dos minutos com preços velhos no scanner, nunca nas posições | Cobertura | A lista espera 10 s e a cotação 2 s. `p2 scanner nos 24 horas` |
| Depois de uma queda curta, o scanner ficava 5 min sem a rede com o nó já respondendo | **Confirmado** na simulação | Cada leitura guardava a própria pausa | Compras sem a segunda fonte | Um nó que voltou para uma leitura volta para todas. Limite e rede errada continuam esperando. `p2 scanner posicoes` |

### Requisitos

| Requisito | Onde | Teste | Falta |
|---|---|---|---|
| Vários nós por rede, escolha por saúde | `src/151`, `src/264` | `nos escolha` | O terceiro nó da Solana não foi provado: a conexão é encerrada neste ambiente, e não sabemos se é só aqui |
| Identidade, atraso do bloco e formato | `src/151`, `src/261` | `nos escolha`, `nos sem fonte` | |
| Mesmo operador não confirma a si mesmo e divide um limite | `src/201`, `src/152` | `nos metodo` | O limite da PublicNode não é publicado. O programa usa no máximo 120 por minuto |
| `Retry-After`, espera crescente com variação, volta gradual | `src/201`, `src/264` | `nos metodo`, `nos 24 horas` | |
| Posições antes da descoberta e dos estudos | `src/201`, `src/262` | `cota`, `nos 24 horas` | |
| Nó próprio opcional | `src/264`, aba Scanner | `nos proprio`, `janela`, `nos zip` | Cifrado pelo Windows e chamado só de "nó próprio" |
| Rede degradada: causa, última resposta, tempo e próxima tentativa | `NetHealth`, aba Scanner | `nos sem fonte` | O bloqueio das compras é do ciclo, na integração |
| 24 horas com 429 em tudo no primeiro nó | `tests/TresNos.cs` | `nos 24 horas` | Relógio simulado, não rede real |
| Descoberta em três redes | `src/260`, `261`, `262`, `265` | `lista`, `mercados`, `migracoes` | BNB sem mudança |
| Medidas separadas de atraso | `src/262`, relatório do scanner | `migracoes` | A fonte não diz a hora da divulgação, então esse atraso não é medido |
| Suporte por DEX | `src/265`, aba DEX | `migracoes` | Ver abaixo |

Na simulação de 24 horas, com uma posição aberta em cada rede, nenhuma ficou sem preço. O nó que recusava foi tentado 27 vezes, no fim de hora em hora, e a fonte voltou a ser usada sozinha. Nenhuma passou da cota.

### Suporte por DEX

| Rede | Completo | Parcial | Sem suporte |
|---|---|---|---|
| BNB Chain | PancakeSwap e Four.meme, no motor V7.4 | | |
| Solana | PumpSwap | Curva da Pump.fun, Raydium, Meteora, Orca: preço sem segunda fonte, e por isso sem compra | Jupiter, que é um agregador |
| Ethereum | Uniswap V2 e V3 | Uniswap V4, outras com formato V2 ou V3, e os demais formatos sem compra | |

Ficam para a P2.1: pools novos da Meteora pela API oficial, leitura das reservas da Raydium, da Meteora e da Orca, e cotação de rota da Jupiter.

### Rede real

Programa inteiro, três redes ligadas, regras normais, em 01/01/2027. Isto é prova de funcionamento, e não de resultado.

| Rodada | O que aconteceu |
|---|---|
| 25 minutos, sem interferência | 240 respostas do nó da Solana, 95 do nó da Ethereum e 228 do DEX Screener para as duas redes, sem nenhuma recusa. Solana: 86 de 90 mercados com preço atual no fim. Ethereum: 9 de 10. Nenhuma compra: nenhum mercado passou em todas as regras |
| Descoberta na mesma rodada | 15 mercados criados durante a rodada, vistos pela migração. Da criação à descoberta, 22 s na mediana, e o preço veio na mesma hora. Nenhum apareceu pelas listas de divulgação enquanto era novo |
| 3 min e 30 s com o primeiro nó recusado e os outros sem conexão | A rede ficou degradada e voltou sozinha quando o primeiro nó respondeu |
| Mesma recusa, com o segundo nó alcançável, antes da correção | 23 respostas e 14 recusas HTTP 403: o defeito das 10 contas |
| Mesma recusa, depois da correção | 96 respostas do segundo nó e nenhuma falha. 81 de 84 mercados com preço, 46 com reservas lidas |

O 429 destas rodadas foi criado pelo teste, e não pelo nó. O 429 real, da busca por dono em lote, foi reproduzido à parte. Em 33 leituras dos 25 minutos, a cadeia e o DEX Screener diferiram mais de 15%. É só um aviso do scanner: antes de uma compra, o ciclo lê a cadeia de novo e compara os dois preços.

**O que ainda não foi provado:** dias seguidos de uso, uma posição aberta durante uma troca real de nó, o terceiro nó da Solana e a exportação em ZIP, que só roda no Windows (`p2 scanner nos zip`).

### Fontes consultadas em 01/01/2027

- Nós: [Solana Foundation](https://solana.com/docs/references/clusters) (100 consultas em 10 s, 40 por método, sem garantia), [PublicNode](https://www.publicnode.com/terms) (aceita programas, sem limite publicado), Solana Vibe Station (com limite e sem conta). Ficaram fora os que pedem chave ou não atendem a Solana de graça.
- [Transação versão 1](https://docs.chainstack.com/docs/solana-transaction-v1.md), ativa na rede desde setembro de 2026: quem pede a versão 0 recebe erro.
- [Conta de migração da Pump.fun](https://docs.getblock.io/guides/how-to-build-pump.fun-to-pumpswap-and-raydium-migrations-listener-with-getblock.md), de terceiros, conferida em transações reais. Os programas estão na [documentação da Pump.fun](https://docsearch.algolia.com/mcp/docs/repo/pump-fun/pump-public-docs).
- APIs: [Raydium](https://docs.raydium.io/sdk-api/rest-api.md), Meteora ([DAMM v2](https://docs.meteora.ag/developer-guides/damm-v2/api-reference/overview.md) e [DLMM](https://docs.meteora.ag/api-reference/dlmm/overview.md)), [Jupiter](https://developers.jup.ag/docs/portal/rate-limits.md).
