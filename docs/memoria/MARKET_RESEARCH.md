# Observações de mercado

Atualizado em 27/12/2026. São contagens de **uma única madrugada** da 521, com cerca de 9 horas e 1.929 contratos. Descrevem aquela sessão e não sustentam regra nenhuma.

## Observado

| Observação | Número | Origem |
|---|---|---|
| Nomes repetidos são comuns | 358 nomes se repetem. O maior caso tinha 48 contratos | PR 17 |
| Ser o primeiro não protege | 62 de 74 primeiros conhecidos perderam mais de 90% da liquidez | PR 17 |
| O destino mais comum do rejeitado foi o pool esvaziado | 115 de 161 com estudo completo, mediana de 7,3 minutos | PR 18 |
| Metade dos contratos ainda estava na curva da Four.meme | 978 de 1.929 | PR 18 |
| Falta de dado de segurança é a regra em token novo | "Permissões não verificadas" foi o motivo final em 225 contratos | [REVISAO-INTEGRACAO](../../REVISAO-INTEGRACAO.md) |

A classificação das rejeições dos PRs 17 e 18 é exploratória. A do PR 18 usa as regras R2 e **não deve ser citada como taxa de acerto**.

## Custos

- Uma entrada de US$ 5 com imposto de 1% por lado precisa de alta perto de 8% para empatar. Com 2% por lado, perto de 11%.
- Gas fixo pesa mais em entradas pequenas. Taxa, imposto e desvio crescem com o valor.
- O custo real não foi medido. Autorização de venda, transação que falha e ataque de ordem intercalada não são simulados.

## Narrativa

Há duas coisas diferentes com o mesmo nome:

| | Inferida pelo mercado | Confirmada por evidência social |
|---|---|---|
| De onde vem | Nome do token, volume e atividade do grupo | Publicações com autor, hora e contrato |
| Situação | Usada pelo setup Narrativa | Só observação. Nunca teve dado real, porque o J7 está desligado |
| Pode dizer | "O grupo está com volume" | "Estas contas falaram disto a esta hora" |

Separar as duas nas telas e nos registros é a proposta P1 do [ROADMAP](../../ROADMAP.md#propostas-futuras).

## Sem resposta ainda

- O comportamento muda com horário, dia da semana ou regime de mercado?
- O mesmo criador está por trás das cópias? O criador era conhecido em só 341 contratos.
- Quanto dura uma alta depois da realização parcial?
