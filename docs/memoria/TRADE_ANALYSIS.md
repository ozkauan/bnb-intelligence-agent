# Lições das operações

Atualizado em 27/12/2026. Só conclusões técnicas de operações **simuladas**. Horários, valores, carteira e sessão não entram aqui, porque o repositório é público.

**Poucas operações não medem rentabilidade.** Servem para achar defeitos e virar teste de regressão.

## Casos

| Caso | O que ensinou | Situação | Teste |
|---|---|---|---|
| Ave | O stop foi legítimo. A investigação revelou que a hora de recebimento era usada como hora do preço | Concluído | Refeito com os números do diagnóstico, fora da suíte |
| GMC | A compra repetiu a cotação da ordem, e a venda final usou uma cotação antiga | Concluído, corrigido na 524 | `524 operacao GMC entrada` e `saida` |
| Quantum Dog (量子狗) | Compra em perda de força, com narrativa só de mercado e no perfil mais permissivo. O stop agiu na primeira cotação válida | Concluído | `524 operacao quantico entrada` e `saida` |
| POPCZ | Sem regressão. A 524 compraria um ciclo depois, 0,9% mais barato, com a mesma estratégia e perfil, e ganharia 15% menos porque a venda parcial sairia antes. Cotações antigas apareceram na 521, e nenhuma causou venda | Concluído | `524 operacao POPCZ entrada` e `saida` |

Com os mesmos dados, a 524 não faria as compras de GMC e Quantum Dog **naqueles momentos**. Evitaria uma perda e abriria mão de um ganho. Se compraria mais tarde, não há dados para saber. Reconstrução em [REVISAO-OPERACOES-521](../../REVISAO-OPERACOES-521.md).

**Limite dos três casos:** o relógio do computador estava cerca de 3 minutos atrasado, então a estrutura e a razão de volume vieram sem os candles mais novos. Com a hora certa, as entradas poderiam ser outras. Isso é inconclusivo, porque os candles não ficam no diagnóstico.

## Lições

1. **A cotação seguinte importa.** Em GMC e Quantum Dog ela já mostrava queda forte em 5 minutos, e a 521 comprou sem esperar.
2. **O stop líquido chega antes.** Os custos consomem parte dele logo na compra.
3. **O tamanho da entrada muda a saída,** porque muda o peso do gas no resultado líquido.
4. **Alta depois da venda é hipótese,** não erro da saída. Precisa de muitos casos, inclusive os que pioram.
5. **Esperar uma cotação certa tem custo.** Na simulação, a espera da 524 soma cerca de 6 s. O maior atraso vem da própria fonte (PR 24).

## Como auditar uma operação

1. Isole a sessão e a carteira. Não misture períodos.
2. Rode o código da versão que operou, com relógio simulado, e confirme que ele **repete o resultado gravado**. Sem isso, a reconstrução não vale.
3. Rode a versão nova com as mesmas cotações, na ordem em que chegaram.
4. Separe quatro cenários: histórico, versão nova completa, entrada forçada com saídas novas e dados insuficientes.
5. Não use preço futuro, preço do Shadow nem cotação inventada.
6. Transforme o caso em teste, com contrato e pool fictícios e só campos públicos de mercado.
7. Registre aqui a lição, sem dados que identifiquem a sessão.
