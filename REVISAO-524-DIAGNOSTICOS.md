# Revisão da build 524, parte 3: diagnósticos automáticos

Base: branch `claude/524b-compartilhar-pnl` (PR 11), que já inclui a build 522 (PR 13). Item 8 do pedido de 27/12/2026. Não muda o número da build, a coorte nem nenhuma regra do motor.

> **Não mesclar sozinho.** Todo merge na `main` dispara a publicação. Este PR deve entrar junto com os demais da 524, depois da 522 e com autorização do Kauan.

## Quando um relatório é gerado

Tela **Diagnósticos › Automáticos**. Cada motivo tem sua chave.

| Motivo | Ligado de início |
|---|---|
| A cada 6 horas, a cada 12 horas | Não |
| A cada 24 horas | Sim |
| Ao completar as 72 horas de validação, uma vez por trecho | Sim, com o relatório de estabilidade junto |
| Após encerrar operação | Sim, no máximo um a cada 30 minutos |
| Após falha crítica | Sim, no máximo um a cada 30 minutos, com as falhas agrupadas |

Motivos que caem juntos geram um arquivo só. Três dias com o programa fechado geram um relatório, não vários.

Falha crítica é gravação das carteiras bloqueada, Shadow sem gravação, registros parados, validação interrompida por um serviço ou uma exceção isolada. Desligar o scanner ou fechar o programa não é falha.

## Incremental

Cada relatório cobre só o que veio depois do anterior, sem lacuna nem repetição. A comparação com períodos passados usa um resumo de poucas linhas por relatório, então não relê os arquivos antigos. Um relatório da demonstração tem cerca de 15 KB, somando o texto e os dados em JSON.

A limpeza automática remove os mais antigos por idade (60 dias, ajustável) e por espaço (50 MB). O último sempre fica. Os relatórios entram na exportação completa em ZIP.

## O que há em cada um

Resumo das operações por carteira, posições encerradas, motivos das perdas, saúde das APIs, qualidade das cotações, oportunidades rejeitadas, o que o Shadow observou nelas, desempenho por estratégia, consumo de recursos, falhas e inconsistências e comparação.

- As perdas trazem só fatos medidos: a saída registrada, se o preço teria dado lucro sem os custos e se a posição chegou a ficar no lucro. O relatório não adivinha por que o mercado caiu.
- Carteiras não são somadas. Versões diferentes do motor não têm os resultados comparados.
- Menos de 20 posições aparece como amostra insuficiente.

## ChatGPT e Claude: só a preparação

**Esta build não envia nada.** Não há código que abra conexão, campo para chave nem chave de ligar na tela. O que existe em `src/96-AnaliseExterna.cs`:

- Limpeza do texto: credenciais, caminhos, e-mails, endereços e nomes do computador saem. Contratos viram C1, C2. Nomes de tokens viram T1, T2, porque são escritos por estranhos e poderiam levar instruções ao modelo.
- Regras que recusam: desligado, sem provedor, sem modelo, sem preço, sem limite mensal, acima do limite ou sem autorização para aquele texto exato. A autorização vale uma vez, por dez minutos.
- Custo máximo reservado antes do envio.
- Formato dos pedidos oficiais da OpenAI e da Anthropic, nunca testado com as APIs reais.

O botão **Copiar resumo limpo** já permite ler o texto e colar onde quiser.

Falta para uma build futura: guardar a chave protegida pelo Windows, a tela de autorização, o envio e a revisão disso tudo.

## Testes

| Teste | Resultado |
|---|---|
| Suíte completa no Linux | Nenhuma falha |
| Decisões comparadas com a 521, antes de juntar a 522 | 84.076 linhas idênticas |
| 100 operações em 100 horas simuladas, com três reinícios | Cada uma em um só relatório, sem lacuna entre eles |
| Contadores cortados em pontos aleatórios | A soma das partes é igual ao total |
| Disco recusando, queda no meio da gravação, controle ilegível | O período não se perde e as carteiras não são afetadas |
| Texto com nome malicioso de token, contrato, caminho, e-mail e chave | Nada disso sai |
| Montagem do relatório | Cerca de 1 ms na tela; a gravação ocorre fora dela |

## Limites

- **Só dados fictícios até aqui.** Nenhum relatório foi gerado com a carteira real nem com 72 horas reais.
- Os picos de CPU, memória e atraso valem para as horas cheias que o período toca.
- A idade da cotação conta desde o recebimento. O defeito de cotação repetida, já provado na investigação da Ave, é tratado na 522.
- Os estudos do Shadow no relatório são os 250 mais recentes concluídos na sessão.

## Correção da revisão do ChatGPT (27/12/2026), ponto 5

**Confirmado.** Com o controle parado no nº 28 e o par nº 29 completo, o relatório seguinte apagava o 29. O teste novo falha no código anterior por esse motivo. O teste antigo ainda tratava como certo voltar a um número já usado, e foi corrigido.

| Situação | Antes | Agora |
|---|---|---|
| Controle válido, mas atrasado | Reutilizava o número e apagava o par | Retoma número, período, agenda e validação do último relatório da pasta |
| Controle ausente | Recomeçava do 1 e do horário atual | Retoma do mesmo modo. As preferências da tela voltam ao padrão |
| Controle ilegível | Número certo, período recomeçava | Período também retomado. O arquivo ilegível continua preservado |
| Dados gravados, texto não | O par era apagado e refeito | O texto é refeito a partir dos dados, igual ao original |
| Tentativa cortada, sem dados válidos nem texto | Substituída | Continua sendo substituída. É o único caso em que algo é apagado |
| Número repetido por qualquer outro motivo | Apagava | A gravação recusa, e a tentativa seguinte usa o próximo número livre |

Para isso, cada relatório passou a guardar o ponto de corte dos contadores e a agenda que atendeu. O teste “524 diagnostico numeracao” compara o nº 29 byte a byte em todos esses casos e confere que o nº 30 cobre só o que faltava.

## Divergência entre GoPlus e RPC

Os tokens bloqueados por divergência, que a 522 passou a registrar no Shadow, têm uma seção própria no relatório. Não entram na conta das rejeições comuns, porque o mesmo token pode ter os dois estudos.
