# Estudos experimentais juntos: PRs 16, 17, 18 e 19 sobre o PR 15

Frente E da auditoria de 27/12/2026. **Branch temporária de teste. Não mesclar e não publicar.**

## 1. Conclusão

Os quatro PRs funcionam juntos. Com todos os estudos ligados, as compras, as vendas e as decisões do motor ficaram iguais às da versão sem eles. Nenhum defeito dos estudos impede a publicação da 524, e eles não precisam entrar nela.

Um defeito apareceu fora deles, no código comum: **a 521 aceita só duas conexões ao mesmo tempo com a DEX Screener**, e consultas lentas podem atrasar a leitura das posições. Cada estudo novo aumentaria a chance. Já está corrigido no PR 15.

| Ponto | Conclusão | Evidência |
|---|---|---|
| Os estudos mudam compras ou vendas | **Refutado** | Mesmo roteiro de compra, venda parcial e venda final, com e sem os estudos seguindo o próprio contrato comprado: operações e caixa idênticos |
| Os estudos mudam as decisões do motor | **Refutado** | 84.076 linhas idênticas às do PR 15 |
| O sorteio de Monte Carlo prende o monitor | **Refutado** | O stop saiu durante o teste. A leitura mais lenta levou 43 ms no Windows |
| Fonte fora do ar vira falso pool vazio | **Refutado** | Com todas as vagas cheias e a fonte cortada, nada foi marcado como queda |
| Um arquivo perdido afeta os outros estudos | **Refutado** | Cada arquivo foi estragado sozinho. O agente e o outro estudo seguiram |
| A pasta da versão anterior abre | **Confirmado** | Sem os arquivos novos, carteiras e estudos antigos voltam iguais |
| Consultas lentas atrasam as posições | **Confirmado** | Seção 3 |

## 2. Conflitos e dependências

| PR | Commit | Depende de | Conflito |
|---|---|---|---|
| 15 | `3b1645f` | main | |
| 16, custos e tamanho | `450d5a3` | 15 | Nenhum |
| 19, risco e Monte Carlo | `b28f9ec` | **16** | Nenhum. Contém o 16 inteiro |
| 17, concorrentes | `3c5fdae` | 15 | Só no registro dos testes |
| 18, rejeições | `8e8a5bf` | 15 | Uma linha em `src/66-JanelaLaboratorio.cs`: o 16 e o 19 criam abas, e o 18 muda a tela da aba de rejeições. As duas mudanças convivem |

Se um dia forem publicados, a ordem mais simples é 16, 19, 17 e 18. O arquivo único fica com 1,31 MB, abaixo do limite de 2 MB dos atualizadores instalados.

## 3. Conexões com a DEX Screener

- **Causa raiz:** a 521 nunca define `ServicePointManager.DefaultConnectionLimit`. O padrão do .NET é [2 por servidor](https://learn.microsoft.com/dotnet/api/system.net.servicepointmanager.defaultpersistentconnectionlimit). Scanner, monitor, acompanhamento e estudos usam o mesmo servidor.
- **Evidência:** com três consultas de 1,5 s em andamento, a leitura da posição esperou 1,2 s com 2 conexões e 2 ms com 8, no Windows (teste do PR 15). O teste desta frente mostra o mesmo. Nos registros da 521, 201 de 11.847 consultas ocorreram com três ou mais abertas.
- **Impacto:** o monitor pode ler a posição mais tarde. O pior caso teórico é o tempo limite de uma consulta, 12 s. Não há prova de que isso tenha mudado o resultado de uma operação.
- **Correção:** 8 conexões por servidor no início do programa, no PR 15 (`7452ec4`). Não aumenta o número de consultas.
- **Teste:** `estudos juntos fonte lenta`. Na penúltima rodada do Windows ele passou sem mostrar o atraso, porque o servidor estava ocupado e as consultas lentas ainda não tinham começado. Agora ele espera que elas comecem e falha se o atraso não aparecer com 2 conexões.
- **Por que passou despercebido:** os testes usam 32 conexões, e o .NET não aplica o limite a endereços locais.

## 4. Consumo

| Medida | Resultado |
|---|---|
| Consultas à DEX Screener na 521 | 19 por minuto em média, pico de 35 |
| Com todas as vagas dos estudos cheias | 5 consultas por rodada. Os estudos novos somam no máximo cerca de 8 por minuto: 4 do acompanhamento leve e 4 dos concorrentes |
| Outras fontes | Nenhuma consulta a mais. O laboratório de custos e o de risco usam só capturas do computador |
| Memória com tudo cheio | 12 MB gerenciados; 30 KB a mais depois da rodada |
| Análise e gravação dos concorrentes, no máximo de contratos | 288 ms e 252 ms, na thread da janela |
| Gravação do acompanhamento leve | 37 ms |
| Monte Carlo, 1.000 períodos com 404 operações | 1,4 s, fora da janela |
| 47 telas abertas 6 vezes | 5 KB a mais, nenhum objeto gráfico a mais |

O pico somado fica perto de 45 consultas por minuto. Uma resposta 429 em qualquer consulta pausa todas as que usam a mesma cota, inclusive a das posições. Essa regra já existia.

## 5. Compatibilidade entre os estudos

- Cada estudo tem arquivo, vagas e versão próprios. O mesmo contrato pode estar em mais de um e é consultado mais de uma vez.
- Todos comparam as cotações com a mesma memória de acompanhamento, que é separada da memória do motor. Um estudo pode fazer outro descartar uma cotação antiga, nunca o motor.
- O pacote de diagnóstico traz os registros dos concorrentes, das rejeições e da cobertura. Tudo vale para o mesmo instante: um estudo que termina durante a exportação fica fora do pacote inteiro.

## 6. Testes

| Execução | Resultado |
|---|---|
| Windows, primeira junção | 297.944 verificações, nenhuma falha |
| Linux, com o código final dos PRs 15 e 18 | 298.037 verificações, nenhuma falha, decisões idênticas |
| Windows, código final dos cinco PRs (`06b417a`) | 298.062 verificações, nenhuma falha ([execução](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52148152331)) |
| Windows, com o teste da fonte lenta corrigido | Resultado no PR 21 |
| Testes novos | 5 grupos em `tests/IntegracaoEstudos.cs` |

## 7. Limitações

- Preços, tokens e fontes são simulados. Os estudos nunca rodaram juntos com dados ao vivo.
- As consultas por minuto dos estudos são o máximo pelo código, não uma medição de uso real.
- O limite de consultas da DEX Screener não foi testado contra o servidor real.
- O PR 22 (posições vencedoras) ficou fora: é posterior ao pedido desta frente.
- Uso de 72 horas com todos os estudos ligados não foi feito.
