# P2, frente D: análise pós-operação e relatórios

Atualizado em 31/12/2026. Itens 7 e 8 da rodada P2. Não foi publicado nem instalado. A junção é da frente A.

## O que faz

O programa passa a guardar cada operação simulada das três redes, seguir o mercado por 24 h depois da venda e escrever o que aprendeu. Ele só escuta: nenhuma regra de compra, saída ou risco lê esses registros, e nenhuma conclusão muda uma regra sozinha.

| Pedido | Onde aparece |
|---|---|
| Motivo da entrada e da saída, resultado líquido, maior alta e maior queda | Redes, Análise, Operações |
| Comportamento depois da venda | Preço em 5, 15, 30, 60, 240 e 1.440 min |
| Saída que evitou prejuízo ou sacrificou lucro, entrada atrasada, custo que inviabilizou | Acertos e erros |
| Características de vencedoras e perdedoras, operações evitáveis | Acertos e erros |
| Rejeitadas que subiram | Rejeitadas |
| Relatórios de 1h, 6h, 12h, 24h e acumulado | Relatórios, e a pasta `pos-operacao/<rede>` |

Código em `src/270` a `src/275`, testes em `tests/PosOperacao.cs`. A opção `pos_operacao` nasce ligada e não consulta nada. A `depois_da_venda` nasce desligada, porque consulta a rede, e liga junto com as redes no botão da tela Redes. As duas ficam em Configurações. A segunda consulta o DEX Screener só para os mercados da BNB já vendidos ou recusados, no máximo 12 pedidos por minuto, pela cota dos estudos.

## Como cada conclusão é tirada

- **Saída.** Compara o resultado com o que daria vender 1 h depois, com os mesmos custos e a liquidez daquela hora. Só há veredito se a diferença passar de 10% do valor investido. É uma estimativa: ninguém sabe se aquela venda seria possível.
- **Entrada atrasada.** O preço andou 5% ou mais entre a decisão e a compra. O efeito é dado em pontos do valor investido.
- **Custo inviabilizou.** O preço deu ganho e os custos viraram prejuízo. Se falta uma parte do custo, fica desconhecido.
- **Evitáveis.** Só vale aviso que já existia na hora da compra, e a tabela mostra também os ganhos que tinham o mesmo aviso.
- **Características.** Exige 10 vencedoras e 10 perdedoras independentes (contratos do mesmo criador valem um voto), teste exato de Fisher e correção de Holm. Passar no teste é sinal nesta amostra, não prova.
- **Rejeitadas.** Subiu quem pagaria os custos e renderia 20%, com liquidez para vender. A alta de um contrato recusado por segurança ou sem auditoria aprovada é contada à parte e nunca vira oportunidade perdida.
- **Coortes e redes.** Nunca são somadas. Compras manuais e operações anteriores a este registro têm coortes próprias.

## Defeitos achados durante a entrega

Todos eram deste código novo. Nenhum chegou a uma versão publicada.

| Defeito | Situação | Causa e impacto | Correção e teste |
|---|---|---|---|
| O depósito da Solana variava com o preço | Confirmado, corrigido | O valor devolvido ao fechar a conta do token entrava na conta de "e se tivesse mantido" e distorcia o veredito da saída | O depósito fica fixo. `p2 analise ciclo` |
| Mudança de horário criava período vazio ou ainda não terminado | Confirmado, corrigido | A hora que não existe e a hora repetida. O Brasil não tem horário de verão hoje, mas o relógio do computador pode ter outro fuso | `p2 analise periodos` |
| "Maior queda +7%" em quem nunca caiu abaixo da compra | Confirmado, corrigido | Só texto | Agora diz "nenhuma". `p2 analise conclusoes` |

## O que foi testado

- 13 grupos `p2 analise`, com dados fictícios, passam no Mono. Entre eles: reabrir depois de uma queda sem perder operação, linha cortada, arquivo preso por outro programa, limite de disco, mercado que esvazia, cotação dez vezes errada e puro acaso (no máximo 6 sinais falsos em 60 amostras).
- `p2 analise ciclo` usa o ciclo de verdade da Solana e da Ethereum com mercados fictícios. O resultado do registro é igual ao da carteira.
- `p2 analise bnb` e `p2 analise janela` fazem o mesmo com o motor da BNB, e conferem que nenhum pedido sai pelas fontes do agente.
- Os grupos `interface` e `p2` da frente A continuam passando, e a tela foi conferida em imagem a 1366 e 1920.

**Não testado nesta frente:** Windows, `--decisoes`, suíte completa e rede real. A frente A assumiu essas provas, uma vez só, com o conjunto. O computador do Kauan também não foi testado.

## Limites

- O programa fechado não vê o mercado. O horizonte sem cotação fica "sem resposta", e o relatório diz quanto do período foi observado. Ao reabrir, só saem os relatórios das últimas 24 h.
- Na BNB, o preço de descoberta é a primeira cotação que esta sessão viu, e o de decisão é aquele em que a observação começou.
- Mercado que sai do DEX Screener fica desconhecido. Pool vazio visto por cotação não é prova da cadeia.
- Cada rede segue até 1.200 recusas ao mesmo tempo, no máximo 300 delas sem auditoria aprovada. O que passa disso é contado como "recusas sem vaga".
- Cada rede tem 33 MB. No limite saem os dias mais antigos de cotações, com pelo menos dois dias mantidos. Operações nunca são apagadas, então, com muitas delas, a pasta pode passar um pouco disso.
- Com poucas operações, os relatórios dizem que a amostra é pequena. Eles não provam rentabilidade.
