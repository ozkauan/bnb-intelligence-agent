# Observação de BNB Chain, Solana e Ethereum

Rodada P1, frente E, 30/12/2026. **Desligada por padrão, só observação.** Sem merge, publicação ou número de build.

## 1. Conclusão

- **As três redes podem ser observadas lado a lado, cada uma por si.** Cada rede tem cota, arquivos, coorte, contadores e falhas próprios. Nenhuma compra, vende ou usa os filtros da BNB.
- **Um defeito foi confirmado e corrigido na identidade.** O endereço da Solana perdia as maiúsculas, e dois ativos podiam virar um só. Nada usava chaves da Solana, então nenhum dado foi afetado.
- **As decisões do motor são iguais às da 527:** 84.076 linhas idênticas, com e sem os estudos ligados.
- **A rede real nunca foi consultada.** O ambiente de desenvolvimento não alcança a DEX Screener nem os nós. Tudo o que está aqui foi provado com um mercado inventado. O primeiro uso real precisa ser acompanhado.
- **Nada aqui diz que uma rede é mais lucrativa.** Os retornos são brutos, de uma só fonte, e de uma lista de projetos divulgados.

## 2. Hipóteses e defeitos

| Item | Situação | Evidência | Causa ou decisão |
|---|---|---|---|
| A identidade misturava ativos da Solana | **Confirmado**, corrigido | `p1 redes identidade`: duas chaves que só mudam uma maiúscula eram iguais | Todo endereço ia para minúsculas. Agora cada rede diz como escreve o seu. O texto da BNB Chain não mudou uma letra |
| O mesmo endereço ou símbolo em duas redes pode ser contado junto | **Refutado** com a chave nova | `p1 redes observacao`: mesmo símbolo em três redes e mesmos 20 bytes em duas | Chave `rede\|ativo\|mercado\|dex`. O símbolo só gera aviso na tela |
| A queda de uma rede prejudica as outras | **Refutado** na simulação | `p1 redes falhas`: uma hora sem uma rede, e a outra seguiu com 100% das leituras | Thread, cota e pausa por rede. Um 429 da DEX Screener para as três, porque o limite é do computador |
| Observar as redes muda o motor | **Refutado** | `--decisoes` e `--decisoes-estudos` idênticos, e `p1 conjunto motor igual` | O motor não lê nada daqui |
| A mudança de mercado parece uma queda ou uma alta | **Confirmado** como risco, tratado | `p1 redes qualidade`. O estudo 34 do Duet mediu 9,2% de stops falsos por esse motivo | A série do mercado antigo termina com motivo. A nova começa do próprio preço |
| Erro de casas decimais pode virar um retorno de 1.000 vezes | **Confirmado** como risco, tratado | `p1 redes qualidade` | Diferença por potência de dez fica marcada e não serve como preço |
| O custo da rede inviabiliza US$ 5 na Solana ou na Ethereum | **Inconclusivo** | Falta leitura real. O estudo 10 do Duet estimou 9,42% e 9,73% de ida e volta em um pool de US$ 10 mil, contra 3,29% na BNB | O estudo mede só o que a rede cobra. Taxa do pool e impacto ficam com a frente D |
| A cobertura gratuita basta para comparar as redes | **Inconclusivo** | Cabe na cota na simulação | Precisa de dias de uso real |

Os números do Duet vêm do PDF. Os arquivos originais dos estudos não estavam disponíveis, e nenhum protótipo foi copiado.

## 3. O que cada rede lê

| | BNB Chain | Solana | Ethereum |
|---|---|---|---|
| Ativos novos e cotações | DEX Screener | DEX Screener | DEX Screener |
| Casas decimais, oferta e reservas | Acesso experimental | `api.mainnet.solana.com` | `eth.drpc.org`, depois `rpc.flashbots.net` |
| Poderes do criador | Dono do contrato | Emitir, congelar, taxa de transferência | Dono do contrato |
| Eventos | Trocas em 500 blocos | Últimas 100 transações e quantas falharam | Trocas em 100 blocos |
| Custo da rede | Só de trocas reais, com três ou mais | Taxa fixa e prioridade recente | Gas atual. A quantidade é suposta até ler três trocas reais |
| Hora | Bloco | Slot | Bloco |

- **Cada nó prova a rede** antes de ser usado, a cada dez minutos e depois de uma falha. Nó de outra rede descansa uma hora.
- **A BNB Chain aqui é uma coleta à parte**, com os mesmos critérios das outras. Ela não é o que o agente observa. Sem o acesso experimental ligado, decimais, eventos e custo ficam desconhecidos.
- **GeckoTerminal não é usada.** A cota gratuita é pequena e a BNB já precisa dela.
- **Nenhum nó é do agente.** O PublicNode ficou de fora por isso.

## 4. Como a amostra é formada

1. Os ativos entram na ordem em que aparecem, até 120 por rede. Nenhum filtro escolhe quem parece bom. Quem fica sem vaga é contado.
2. Há uma cotação por minuto na primeira hora e a cada cinco minutos até 24 horas.
3. O retorno é medido depois de 5, 15 e 30 minutos, 1, 4 e 24 horas, contra a primeira cotação válida. Sem cotação na janela, o resultado sai vazio, com o motivo.
4. Toda linha gravada tem `rede`, `coorte` e `regras`. A rede é `bsc`, `solana` ou `ethereum`. A coorte muda se uma regra da observação mudar, e não tem relação com a do motor.
5. Cotação parada, salto não confirmado e suspeita de casas decimais ficam no arquivo com a ressalva e não valem como preço.
6. Queda de preço junto com a liquidez não é tratada como erro. Ela é registrada na hora.

**Indicadores por rede:** mercados com preço recente, leituras com preço, motivos do que faltou, intervalo entre preços, tempo da criação à descoberta, tempo de resposta, idade do bloco, decimais lidos, custo e consultas do dia. Ficam em **Laboratório › Experimentos › Redes**, em Segurança e dados e no diagnóstico.

## 5. Consumo medido

26 horas simuladas, com 114 mercados por rede. São medidas do programa, e não da internet.

| | BNB Chain | Solana | Ethereum |
|---|---:|---:|---:|
| Consultas web por hora | 92 | 178 | 206 |
| Disco por dia | 8,7 MB | 9,4 MB | 9,3 MB |

- **Limites:** 6.000 consultas por dia e 60 MB por rede. Com 120 mercados, cabem cerca de seis dias de cotações. Depois saem as mais antigas. Resultados, eventos e estado nunca saem.
- **Memória:** cerca de 16 MB para as três.
- **Tela:** média de 2,4 ms por ciclo com tudo ligado, contra 2,1 ms com tudo desligado (`--consumo 60`).
- **Código:** cerca de 85 KB.

## 6. Testes

`tests/MultichainIdentidade.cs` e `tests/MultichainRedes.cs`, grupos `p1 redes`:

| Grupo | Prova |
|---|---|
| `identidade` | Chaves, base58, endereços recusados, chave da BNB igual |
| `leitura` | Listas, pares e lotes inválidos. Ausência nunca vira zero |
| `cadeia` | Os três adaptadores, custo, nó de outra rede, nó atrasado, segundo nó |
| `observacao` | 26 horas com três redes, homônimos, desfechos únicos, custos publicados |
| `falhas` | Queda de uma rede, resposta inútil, falta de cota, limite do dia |
| `qualidade` | Cotação parada, salto, decimais, queda real, mudança de mercado |
| `disco` | Reinício, relógio, arquivo cortado, outra coorte, disco recusado, limite de espaço |
| `janela` | Desligado não consulta nem grava, uma rede por vez, exportação, tela, fechamento |

Os adaptadores também respondem nos testes conjuntos da rodada, com fontes que mentem e caem.

## 7. Limites

- **Rede real não testada.** Formato, limites e tempo dos nós vêm da documentação e de um teste de terceiros de dezembro de 2026.
- **A amostra não representa todos os tokens novos.** A lista da DEX Screener só tem projetos divulgados.
- **Uma só fonte de preço.** A leitura da cadeia confere as reservas só em pools V2 e no PumpSwap. Uniswap V3 e V4, Raydium e outros formatos ficam sem essa conferência.
- **Saída não é provada.** O estudo não simula venda nem lê honeypot nas redes novas. A autoridade de congelar da Solana gera aviso, e a falta dele não prova segurança.
- **Trocas em 100 ou 500 blocos não se comparam entre redes**, porque os blocos têm tempos diferentes.
- **O endereço público da Solana não é feito para produção**, segundo a própria documentação.

## 8. Antes de ligar

Ligue uma rede por vez em **Configurações**, por um dia, e confira os motivos das leituras sem preço. Comparar redes só faz sentido depois de medir cobertura, custo e saída em cada uma. Compra em outra rede exigiria autorização, regras próprias e coorte própria.
