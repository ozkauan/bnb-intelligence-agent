# Diagnósticos incrementais e resumo determinístico (Frente G)

Base: branch `claude/integracao-522-524` (PR 15). Não muda o número da build, a coorte, nenhuma regra do motor nem nenhum parâmetro.

> **Não mesclar sozinho.** Todo merge na `main` dispara a publicação. Este PR é proposta e espera a revisão do ChatGPT e a autorização do Kauan. Ele não precisa atrasar a 524.

Este relatório não traz horários, valores nem sessões reais. Os testes usam só dados fictícios.

## O problema

O diagnóstico completo repete a história inteira a cada exportação. Quem analisa uma sessão longa precisa reler tudo para achar o que mudou, e cada análise refaz as mesmas contas de um jeito diferente.

## A proposta

Tela **Diagnósticos**, ao lado do botão que já existia:

| Botão | O que entrega | Move o ponto de corte |
|---|---|---|
| Exportar diagnóstico completo | O mesmo de antes, mais `RESUMO.txt`, `resumo.json` e `manifesto.json` | Sim |
| Exportar novidades | Resumo, manifesto e as linhas brutas gravadas desde o último corte | Sim |
| Copiar resumo | Só o texto, para colar onde quiser | Não |

A lista ao lado permite repetir a partir de qualquer um dos 10 últimos cortes, para o caso de um pacote se perder.

**Como funciona o corte.** Os registros em `sessoes/` só crescem. Cada exportação guarda, por arquivo, até que byte leu e o SHA-256 desse trecho. A seguinte confere o trecho antigo e lê só o resto. Uma linha não pode entrar duas vezes nem ficar de fora.

**O corte só avança depois que o ZIP está no lugar.** Se algo falhar antes, o período é coberto de novo pela exportação seguinte.

## Onde está cada item pedido

| Pedido | Onde |
|---|---|
| Identificador da sessão, período | Cabeçalho |
| Eventos novos desde a última exportação | `novos/` (linhas brutas) e contagem por arquivo no manifesto |
| Operações novas, posições abertas | Seções próprias. Uma posição comprada em um corte e vendida em outro continua sendo acompanhada |
| Exceções novas | Tipo, vezes, primeira e última. Separa o tipo inédito do já conhecido |
| Alterações de configuração | Só os parâmetros que mudaram, antes e depois |
| Mudanças de comportamento | Funil, motivos, ciclos, avaliações, Shadow, CPU, memória e atraso da tela |
| Desempenho das fontes | Consultas, úteis, falhas, P50 e P95 por fonte |
| Mudanças de cobertura | Parte dos registros que tinham cada dado, só entre os que passaram do filtro de mercado |
| Comparação com o período anterior | Colunas Antes e Agora em todas as tabelas acima |
| Referências aos originais | `arquivo.csv:L10` é a linha 10 do arquivo original |
| Duplicação, integridade e lacunas | Seção final e `manifesto.json` |

As mudanças são marcadas por limites fixos, escritos no próprio resumo: 25% nas taxas por hora, 5 pontos nas partes, 10 pontos na cobertura e P95 dobrado, sempre com amostra mínima. Servem para dizer o que ler primeiro. **Não são teste estatístico** e não indicam causa.

## Relação com o que já existia

| | Diagnósticos automáticos (PR 12) | Novidades (este PR) |
|---|---|---|
| Origem | Contadores em memória | Linhas gravadas em disco |
| Quando | Agenda, encerramento, falha | A pedido |
| Refazível por outra pessoa | Não, só pelo programa | Sim, a partir dos arquivos |
| Traz as linhas brutas | Não | Sim |

Os dois ficam. O automático não foi alterado.

## Resultados

| Hipótese | Resultado | Evidência |
|---|---|---|
| Os registros só crescem, então dá para cortar por posição | **Confirmada** | Dois pacotes reais da mesma sessão da 521: todos os registros do primeiro são prefixo exato dos do segundo |
| Primeiro pacote mais novidades é igual ao segundo | **Confirmada** | 242 arquivos reconstruídos, 242 idênticos byte a byte, conferidos por um programa separado em Python |
| O contexto necessário cai | **Confirmada nesse caso** | ZIP de 46 MB vira 2,3 MB, e o resumo tem cerca de 7,5 mil caracteres |
| Os números do resumo estão certos | **Confirmada nesse caso** | Operações, resultado, custos, recusas do RPC e maior atraso da tela iguais aos do diagnóstico completo |
| A ordem e a linha dela no registro têm o mesmo horário, ao milésimo | **Refutada** | Defeito da primeira versão deste PR, achado pelo teste com ordens durante a exportação. O registro é escrito um instante antes de a ordem receber a hora. Às vezes o resumo acusava uma divergência que não existia. Agora cada linha é ligada à ordem mais próxima, uma a uma |
| O arquivo de acompanhamento diz quais posições estão abertas | **Refutada** | Ele só conhece a posição depois da primeira avaliação. Uma compra logo antes da exportação aparecia como ausente da carteira. Agora a lista sai da própria carteira, no mesmo passo do corte |
| Linha idêntica prova gravação repetida | **Refutada** | `api_health` tem linhas idênticas legítimas, de consultas iguais feitas no mesmo instante. Elas contam e ficam anotadas |
| Queda na taxa de estudos do Shadow indica defeito | **Refutada** | A primeira versão marcava isso. Os estudos duram duas horas e começam em ondas. Agora a taxa só é marcada com 4 horas ativas nos dois lados |

## Testes

| Grupo | O que prova |
|---|---|
| `novidades cortes` | Mais de 40 cortes em pontos aleatórios, também no meio de uma linha: cada linha em um só corte, partes juntas iguais ao original, 12 posições que atravessam cortes encerradas uma vez cada, mesmo texto em três idiomas do sistema |
| `novidades conteudo` | Nada marcado quando nada muda. Rejeição, fonte, cobertura, configuração e exceção marcadas quando mudam. Cada referência leva à linha certa. Troca de sessão. Nome malicioso de token limpo |
| `novidades integridade` | Trecho alterado, arquivo menor, ausente, parte faltando, linha repetida, relógio para trás, linha ilegível, linha cortada, silêncio do programa, registros interrompidos, compra repetida, resultado que não fecha, carteira diferente dos registros, arquivo compactado, arquivo inacessível |
| `novidades exportacao` | Janela real: linhas gravadas durante a exportação ficam para a seguinte, credencial removida, falha não move o corte, completo continua inteiro, refazer de um corte antigo, reinício, controle ilegível |

Dez defeitos foram plantados no código, um por vez. Os testes pegaram os dez.

Depois da junção com o commit `7452ec4` do PR 15 (exportação em um só instante), o teste `524 exportacao durante operacoes` também confere o resumo do pacote completo. Ele achou os dois defeitos da tabela acima e pegou um décimo primeiro defeito plantado, o corte dos registros tirado depois das carteiras.

As decisões do motor foram comparadas com as do PR 15: 84.076 linhas idênticas.

Resultado no Windows: ver o fim deste arquivo.

## Limites

- **Só funciona a partir da build que incluir este código.** A 521 instalada não gera novidades. Para pacotes antigos existe `Testes.exe --novidades <pacote 1 aberto> <pacote 2 aberto> <saída>`, só para verificação.
- O primeiro corte cobre a sessão atual inteira. As sessões anteriores são só marcadas e continuam no diagnóstico completo.
- Arquivo que não mudou de tamanho não é relido. Uma troca de conteúdo com o mesmo tamanho não seria percebida.
- `observacoes.csv`, `estudos.json` e `shadow_state.csv` são refeitos pelo programa a cada exportação e ficam só no completo.
- Uma posição aberta antes do primeiro corte lido aparece como problema de integridade, porque a compra não está nos registros lidos.
- Os horários do resumo são os do computador. Se o relógio dele estiver errado e o programa souber disso, o resumo avisa, mas não converte os horários.
- Se o programa for encerrado entre salvar o ZIP e gravar o corte, o período sai de novo no pacote seguinte, com o mesmo número e outro identificador.
- O resumo contém contratos públicos, operações simuladas e resultados. Nada é enviado, mas quem cola o texto em uma IA está compartilhando isso.
- Nomes de tokens são escritos por estranhos. Eles saem cortados e limpos, e o cabeçalho avisa que nunca são instruções. Isso reduz o risco, não o elimina.

## Onde mexe no código existente

- O corte dos registros usa `DiagnosticsLog.Cut()`, do PR 15. `src/01-Diagnosticos.cs` não muda mais.
- `src/33-JanelaDiagnosticos.cs`: o diagnóstico completo gera o resumo antes da limpeza e guarda o corte no fim. Se essa parte falhar, o completo sai como antes.
- `src/67-JanelaConfiguracoes.cs`: os botões.
- O resto é novo: `src/99-Novidades.cs`, `src/99-JanelaNovidades.cs` e `tests/Novidades.cs`.

## Resultado no Windows

| Commit | Resultado |
|---|---|
| `efaadc6`, primeira versão | 294.814 verificações, 0 grupos com falha |
| `74a53cc`, junção com `7452ec4` do PR 15 | 294.914 verificações, 1 grupo com falha: `524 relogio do computador`. Os grupos deste PR passaram |
| Junção com `a4c3482` e `3b1645f` do PR 15 | A verificação "Compilar e testar" do PR 23 mostra o resultado |

Aquela falha vinha do PR 15, que ficou vermelho no mesmo commit `7452ec4`. O Windows escreve sozinho a hora na resposta de um servidor local, e o teste não conseguia simular outra hora. O PR 15 corrigiu o teste em `a4c3482` e passou no Windows. Este PR só recebeu essa correção.
