# Fontes de dados

Atualizado em 27/12/2026. Limites e preços mudam: confira a página oficial antes de decidir. Preços e links de cada fonte estão no [ROADMAP](../../ROADMAP.md#fontes-de-dados-e-custo).

## Em uso

| Fonte | Para quê | Chave | Se falhar |
|---|---|---|---|
| DEX Screener | Preço, liquidez, volume, compras e vendas | Não | Sem compra e sem avaliação da posição |
| GeckoTerminal | Candles, descoberta e segunda cotação | Não | Sem entrada |
| GoPlus | Segurança, impostos e holders | Não | Sem entrada. A saída usa o último imposto conhecido |
| Honeypot.is | Simulação de venda e segunda leitura | Não | Usa só a GoPlus |
| RPC PublicNode | Contrato, holders e transferências | Não | Sem entrada |
| Nós públicos da BNB Chain e NodeReal | Reserva e segunda prova de pool vazio | Não | A perda não é confirmada |
| Cointelegraph RSS | Notícias | Não | Sem efeito nas regras |
| X, J7 e Axiom | Opcionais, desligados | Sim | Sem efeito nas regras |

## Uso medido

Cerca de 9 horas da 521, só chamadas que saíram pela rede.

| Fonte | Média por minuto | Pico | Limite gratuito encontrado | Folga |
|---|---:|---:|---|---|
| DEX Screener | 18,7 | 34 | 300 por minuto nas rotas usadas, segundo terceiro | Grande |
| GeckoTerminal | 1,0 | 4 | Cerca de 5 por minuto | **Pequena** |
| GoPlus | 1,3 | 7 | Sem chave, não confirmado | Desconhecida |
| Honeypot.is | 0,8 | 6 | Não publicado | Desconhecida |
| PublicNode | 3,4 | 21 | Não publica | Desconhecida |

Não aumente o uso da GeckoTerminal. Fontes e detalhes em [REVISAO-INTEGRACAO](../../REVISAO-INTEGRACAO.md), seção 5.

## Comportamentos que enganam

- **DEX Screener não informa a hora do preço** e repete a mesma resposta por 25 a 30 s em cada endereço consultado. Dois endereços podem trazer fotos de momentos diferentes. O conteúdo novo já nasce cerca de 11 s atrás da cadeia, medido em um só pool por 11 minutos (PR 24).
- **O cabeçalho `Age` diz a idade da cópia, e a primeira resposta costuma vir sem ele.** Falta de `Age` não significa cotação nova.
- **GoPlus pode devolver leitura antiga.** Criador em 100% com 0 ou 1 holder apareceu em centenas de contratos novos. A resposta não traz data, então a causa é hipótese.
- **GoPlus sem campos de segurança** costuma ser token novo demais. O bloqueio é intencional.
- **`eth_getLogs` com erro −32602** é, muito provavelmente, nó atrasado em relação ao bloco pedido. A 524 tenta de novo até 3 vezes e grava a mensagem. A 521 não grava.
- **Linhas idênticas em `api_health` são legítimas:** consultas iguais feitas no mesmo instante. Não provam gravação repetida (PR 23).
- **HTTP 200 vazio não é sucesso.** Conta como "sem conteúdo".
- **`owner()` e `paused()` ausentes** são normais em muitos contratos.
- **Honeypot.is responde 404** para token desconhecido. Não é queda da fonte.
- **Os nós oficiais da BNB Chain não aceitam `eth_getLogs`.** Não substituem o PublicNode nas transferências.

## Proteções existentes

Pausa compartilhada após HTTP 429, com respeito ao `Retry-After`. Pausa após falhas seguidas no Honeypot.is. Orçamento próprio para a GeckoTerminal, com prioridade para o que importa. Evidência vence: 2 minutos para cotação e 5 para auditoria.

## Se precisar de reserva para `eth_getLogs`

A primeira candidata é a Ankr gratuita. Exige cadastro do Kauan, teste na BNB Chain e autorização. Só vale a pena se os erros medidos na 524 continuarem.
