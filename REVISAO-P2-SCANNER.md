# Scanner simultâneo da Solana e da Ethereum

Rodada P2, frente B, 31/12/2026. **Desligado de fábrica, só Paper Mode.** Sem merge, publicação ou número de build. A BNB Chain continua no scanner do motor V7.4, que não foi alterado.

## 1. Conclusão

- **As duas redes novas procuram mercados ao mesmo tempo que a BNB**, cada uma com threads, cota, pausas e arquivos próprios. O scanner não compra nem vende: entrega mercados e preços ao ciclo.
- **A parada de uma rede não para a outra, nem as saídas de nenhuma das duas.** Provado com falhas simuladas: 10 minutos de queda, HTTP 429 ou resposta inválida, e o preço das posições nunca passou de 12 s.
- **Funcionou na rede real, por pouco tempo.** Duas rodadas curtas, em 31/12/2026, sem nenhuma recusa das fontes. Nenhum 429 real foi visto, então a recuperação de um limite só foi provada na simulação.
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
| Descoberta | Cinco listas do DEX Screener, pedidas uma vez para as duas redes. Na Ethereum, também os contratos que criam os mercados |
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
- **A lista da Solana é de projetos divulgados**, não de todos os tokens novos.
- **O limite do DEX Screener para as rotas de preço não é publicado.** O programa supõe 60 por minuto, somando tudo. Outro programa no mesmo endereço de internet fica fora da conta.
- **Os nós são públicos e gratuitos**, sem garantia. Faltam dias de uso real para saber quanto aguentam.
