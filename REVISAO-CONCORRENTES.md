# Tokens concorrentes e imitadores (Shadow)

Seção 8 da auditoria de 27/12/2026. PR independente, feito sobre a integração da 524 (PR 15). **Não publicar nem fazer merge sem a autorização do Kauan e a revisão do ChatGPT.**

O estudo só observa. Nenhuma regra do motor lê os arquivos novos, e nada muda em compras, stops, take profits, valores, limites, perfis, bloqueios ou na regra GoPlus versus RPC. O número da build não mudou.

## 1. Conclusões

Base: diagnóstico da 521, só o trecho validado, com 1.929 contratos. Os números de "disputa" vêm do código deste PR rodando sobre esse registro, na ordem em que os dados chegaram. Foram 21 disputas, com 44 contratos. Os 62 de 74 e os 341 criadores vêm de uma contagem separada, feita por script sobre os mesmos arquivos.

| Ponto | Conclusão | Evidência |
|---|---|---|
| Vários contratos disputam o mesmo nome | **Confirmado** | 358 nomes repetidos. Exemplos: bunni (48 contratos), 羊羊得 (37), 量子狗 (27) |
| O +708,42% de 量子狗 era uma oportunidade executável | **Inconclusivo** | O contrato manteve a liquidez, mas o preço teve saltos, intervalos de até 60 s entre cotações, e mint e blacklist não foram verificados. Não é lucro perdido |
| Ser o primeiro contrato protege | **Refutado como proteção** | Entre os que chegaram a US$ 2.000 de liquidez, 62 de 74 primeiros conhecidos perderam mais de 90% dela |
| O mais antigo dura mais que os rivais do mesmo momento | **Inconclusivo** | Em 60 min: 70% contra 10% dos outros, mas em só 10 disputas |
| O maior market cap dura mais que os rivais | **Inconclusivo** | Em 60 min: 80% contra 0%, nas mesmas 10 disputas |
| A maior liquidez dura mais | **Sem sinal até aqui** | Em 60 min: 40% contra 40%, em 10 disputas |
| Mesmo criador por trás das cópias | **Inconclusivo** | O criador era conhecido em só 341 contratos. Dois dos 量子狗 têm o mesmo criador |
| O contrato citado nas redes vence | **Inconclusivo** | Nenhum dado: o J7 está desligado |
| O Shadow atual esconde perdas totais | **Confirmado** | Queda de 99% ou mais vira "Extremo bruto nao validado" e sai das medianas |

Dez disputas de uma única sessão não sustentam regra nenhuma. O estudo só deixa de avisar "Poucos casos" a partir de 30, e mesmo assim continua descritivo.

## 2. No formato pedido (seção 11)

- **Causa raiz:** o agente avaliava cada contrato sozinho. Não havia registro de que outro contrato com o mesmo nome existia ao mesmo tempo. No Shadow, o mesmo limite que protege contra preço falso descarta também a perda total verdadeira.
- **Impacto nas operações:** nenhum. O arquivo de decisões ficou **idêntico, byte a byte**, ao da integração (84.076 linhas, 339 aprovações, 1.954 operações).
- **Correção aplicada:** nenhuma no motor. Este PR acrescenta o estudo, os registros e duas abas. A exclusão dos extremos no Shadow atual não foi mexida aqui: pertence à seção 9.
- **Teste de regressão:** `tests/Concorrentes.cs`, 7 grupos e 89 verificações.
- **Limitações:** seção 5.

## 3. Como funciona

**Quem é comparado.** Contratos com símbolo ou nome inteiro igual, sem diferença de maiúsculas ou cifrão. Não há cadeia: se A parece com B e B com C, A e C não se juntam. O nome só diz quem comparar. Cada contrato e pool tem a própria linha, e resultados nunca são somados pelo ticker.

**Papel de cada contrato**

| Papel | Quando |
|---|---|
| Primeiro conhecido | Pool mais antigo entre os vistos, com 5 min ou mais de vantagem |
| Posterior | Veio 5 min ou mais depois. Só isso não é imitação |
| Imitação provável | Veio depois **e** tem outro tipo de indício: mesmo criador de outro contrato do nome, ou as fontes sociais citaram outro |
| Ordem indefinida | Idade desconhecida, ou empate entre os mais antigos |

**O que foi pedido e onde está**

| Item | Como entra |
|---|---|
| Contrato, pool e horário de criação | Chave de cada linha; idade do pool |
| Origem e identidade da narrativa | Assunto social, quando há cobertura |
| Liquidez e evolução | Primeira leitura, pico, atual. "Queda" exige duas leituras abaixo de 10% do pico, com 25 s ou mais entre elas |
| Compradores únicos | **Aproximação:** holders no tempo e carteiras que receberam o token na amostra |
| Distribuição e concentração | Top 10 e criador |
| Volume e qualidade da atividade | Volume, compras e vendas em 5 min, volume sobre liquidez |
| Contrato citado | Sim, não ou "sem cobertura". Sem cobertura nunca vira "não" |
| Atividade coordenada | Mesmo criador, 3 ou mais contratos do nome em 15 min, 5 ou mais carteiras no mesmo bloco |
| Market cap relativo | Fatia do total entre os vivos, agora e 30 min antes. Só quando todos têm market cap |
| Qualidade e cobertura | Contagem de 10 evidências e lista do que falta |

**Disputas.** Um caso abre quando dois ou mais contratos do mesmo nome têm cotação utilizável no mesmo momento. Os fatos do início são congelados. O fim é medido em 30, 60 e 120 min: com liquidez, queda de liquidez ou sem dados. Queda conta como perda total. Alta extrema não confirmada não conta como resultado. Se um lado não tem dados, o caso é inconclusivo.

**Sem futuro.** Um teste refaz a análise a cada 5 minutos só com o que já tinha chegado e compara com a análise ao vivo.

**Registros.** `concorrentes.csv` (uma linha por mudança) e `concorrentes_estudos.csv` (início e fim de cada caso). A memória fica em `concorrentes.json`. Se o arquivo estiver ilegível, ele é preservado, os casos novos ficam suspensos e o agente segue normal.

**Consultas.** Só usa a DEX Screener, que já era usada, no máximo uma consulta a cada 30 s e somente com caso aberto. Limite de 30 contratos em acompanhamento. Nenhum serviço ou credencial novos.

## 4. Testes

| Teste | Resultado |
|---|---|
| Grupos novos | 89 verificações, sem falha |
| Suíte completa no Linux, em grupos | Sem falha |
| Decisões do motor contra a integração | Idênticas |
| Todas as páginas em 10 tamanhos de janela | Sem falha |
| 6.000 contratos em memória, o máximo | Cerca de 60 ms por análise, a cada 30 s; gravação de cerca de 250 ms, a cada 5 min e quando abre um caso |
| Windows, primeira versão (`e8af19f`) | 294.532 verificações, sem falha |
| Windows, sobre o código final do PR 15 (`1244321`) | 294.749 verificações, sem falha |
| Windows, já com a segunda revisão do PR 15 | Resultado no PR |

Para repetir a análise em uma sessão de diagnóstico, sem internet: `Testes.exe --concorrentes <pasta da sessão> [início em UTC]`. Os dados brutos não estão no repositório.

## 5. Limitações

- **Não rodou ao vivo.** Os testes usam dados simulados. O diagnóstico real foi só relido, e nele o programa não perguntava o preço dos rivais: 10 dos 40 finais de 60 min ficaram sem dados.
- **Os casos do diagnóstico são selecionados.** Só entram contratos que a 521 já acompanhava com cotação recente, então não representam todos os rivais.
- **Nome igual não prova a mesma origem**, e nomes parecidos ou traduzidos não são juntados.
- **"Primeiro" é entre os vistos pelo radar.** Pode haver um mais antigo fora dele. A idade é a do pool, não a do contrato.
- **Compradores únicos de verdade não existem nos dados atuais.** Uma pessoa pode ter várias carteiras.
- **Queda de liquidez é o que a DEX Screener mostrou.** Não prova na blockchain quem retirou, nem que foi golpe.
- **A análise e a gravação usam a mesma thread da janela.** No máximo de contratos, somam pausas curtas. Elas aparecem com nome no registro `atrasos_tela.csv`.
- **Tamanho da entrada não testado.** O resultado bruto não mostra se seria possível vender naquele preço.
- **Limites da versão R1 são um palpite inicial**, não ajustados a resultados. Mudar qualquer um exige versão nova, para não misturar amostras.

## 6. O que não recomendo ainda

Não transformar nada disso em filtro ou bônus de compra. O passo útil é acumular 30 ou mais disputas por evidência, em dias diferentes, e só então decidir se vale um teste separado.
