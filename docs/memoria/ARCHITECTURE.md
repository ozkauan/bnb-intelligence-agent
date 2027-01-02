# Arquitetura

Atualizado em 02/01/2027, sobre a build 529.

## Visão geral

Um único executável WinForms, em C# 5 e .NET Framework 4.5 ou mais novo. O código fica em `src/`, dividido por responsabilidade, e o `juntar.ps1` reúne tudo em um só `Agent.cs` na publicação.

**Por que um arquivo só:** o atualizador baixa o código-fonte assinado, confere hash e versão e compila na máquina do usuário, com referências fixas. Por isso não há NuGet, WPF nem WebView2.

**Atualizador e canal** (desde a 528). O código fica em `atualizador/`, e os testes em `tests/atualizador/`.

| | Atualizador antigo | Atualizador 2 |
|---|---|---|
| Arquivo no canal `updates` | `update.json`, formato 1 | `v2/manifesto.json` e `v2/codigo-N.gz`, formato 2 |
| Código, no máximo | 2.097.152 bytes | 16.777.216 bytes, com pacote de até 6.291.456 |
| Sem versão nova | Baixa o pacote inteiro e compila de novo | Baixa cerca de 1 KB e não compila |
| Queda no meio da troca | Pode perder a versão anterior | Conclui ou volta na próxima abertura |

Os dois recebem a mesma versão enquanto o código couber em 2 MiB. Acima disso, `update.json` para na última versão compatível, que precisa trazer o atualizador 2 dentro do programa (`src/140` a `142`). `empacotar.ps1` recusa publicar sem isso. A troca do atualizador é pedida pelo usuário, em **Configurações**.

## Ciclos

| Relógio | Intervalo | O que faz |
|---|---|---|
| Scanner | 30 s | Busca tokens, audita contratos, avalia e abre observações |
| Monitor | 5 s | Cotações de posições, filas e observações. Executa saídas e ordens |
| Acompanhamento | 15 s | Shadow, retornos e fichas. Nunca altera o motor |
| Social | 15 s | Narrativas e J7, só observação |
| Saúde | 30 s | Registro de vida, memória e patrimônio |

Scanner, monitor, ordens e saídas passam pela **thread da tela**. As consultas de rede rodam fora dela. Travar a tela atrasa um stop.

## Fluxo de uma operação

`Scan` → `Accept` (confere a cotação) → `Reject` (todas as regras) → observação → `ProcessWatch` → fila → `ProcessPending` → `BuyCore` → `ManageExits` → `SellCore`

As regras de cada passo estão em [STRATEGIES](STRATEGIES.md).

## Mapa do código

| Arquivos | Conteúdo |
|---|---|
| `01`, `33`, `72` a `76` | Diagnóstico, saúde das fontes, custos, integridade e estabilidade |
| `02`, `39` | Shadow e estudos |
| `03`, `04`, `70` | Token, evidências e origem dos dados |
| `05`, `12`, `28` | **Regras:** perfis, bloqueios de contrato, limites e decisão |
| `06`, `20`, `79` | Carteiras virtuais, gravação e recuperação |
| `10`, `30`, `42` | **Cálculos** de compra, venda e saída, e Auto Paper |
| `09`, `11`, `44` | Replay |
| `13` a `17`, `36` | Acesso às fontes |
| `24` | **Monitor** de 5 s, fila e observação |
| `77`, `78` | **Integridade das cotações** e quarentena de liquidez |
| `80` a `82` | Viabilidade e fichas |
| `84` | Hora da rede |
| `83` | Registro de atrasos da tela |
| `85` a `89` | Inteligência social e J7 |
| `90` a `94` | Portfólio, cartão de PNL (modelos ZIKAO e clássico, editor, moeda e totais) e vídeo |
| `95`, `96` | Relatórios automáticos e preparo para análise externa, sem envio |
| `97`, `98` | Laboratório de estratégias |
| `100` a `139` | Estudos de cadeia, risco e dados da rodada P0. Só medem. Contratos em [CONTRACTS](CONTRACTS.md) |
| `140` a `142` | Atualizador novo embutido e a troca dele. `140` é gerado por `atualizador/embutir.ps1` |
| `136` a `139`, `150` a `229` | Rodada P1, na 529: modelos, redes, cotações, execução, scanner, operações, forense e a base comum (`200` e `201`). Só medem. Faixas e donos em [CONTRACTS-P1](CONTRACTS-P1.md) |
| `164`, `175`, `202`, `230` a `233` | Rodada P1.1, na 529, só medem: evidências das saídas, conta das operações encerradas, fatos da prontidão e a aba Prontidão |
| `182`, `183`, `240`, `241`, `250`, `251` | Rodada P1.1, **parte da decisão**: scanner corrigido, diário financeiro, opções do motor e filas. `162` também passou para ela. Ver [CONTRACTS-P11](CONTRACTS-P11.md) |
| `252` | Rodada P2, **parte da decisão**: relógio que volta, desligado. Sem a opção, só registra |
| `260` a `307` | Rodada P2, não publicada: scanner e nós (`260` a `264`), registro, relatórios e armazenamento (`270` a `278`), auditoria (`280` a `285`), hipóteses, controle e tamanhos (`290` a `299`), ciclo de Solana e Ethereum (`300` a `305`) e as telas por rede (`306` e `307`). O motor da BNB não lê nada daqui. Ver [CONTRACTS-P2](CONTRACTS-P2.md) |
| `46` a `69` | Telas e componentes. Os `Ui*` não conhecem as regras |

Os PRs experimentais acrescentam `69`, `83`, `84` e `99`. Dois PRs usam `83` e `84` com nomes diferentes, o que não causa conflito de arquivo.

## Dados no computador

Pasta `%LOCALAPPDATA%\BNBIntelligenceAgentV2`. Uma versão compilada à mão usa a mesma pasta.

- **Carteiras:** um JSON por carteira, com número de revisão, cópia anterior e cópias diárias de 7 dias. Na P1.1, cada uma ganha um diário (`.json.diario`), e os originais de um dano ficam em `evidencias-integridade/`.
- **Opções do motor (P1.1):** `motor-experimental.json`. Sem o arquivo, ou ilegível, tudo desligado.
- **Ajustes do motor:** `desk-7.json`, `profile-limits-v59.json` e `prazos-v60.json`. Preferências da tela ficam separadas, em `interface-v1.json`.
- **Estudos e replay:** `shadow-v57.json`, `replay-v70.ndjson` e outros.
- **Registros:** `diagnosticos-v57`, por sessão, com limite de 1 GB.

Arquivo ilegível é preservado, nunca sobrescrito. Campos novos nas carteiras são opcionais, para que uma versão anterior ainda consiga abri-las.

## Testes

`tests/` só é compilado na verificação e nunca chega ao usuário. `tests/Resistencia.cs` roda o programa real contra um servidor local que imita as fontes.

| Comando | Uso |
|---|---|
| `BNB-Intelligence-App.exe --self-test-quiet` | Autoteste, também usado pelo atualizador. Limite de 20 s no antigo e nos workflows, e de 60 s no atualizador 2 |
| `Testes.exe` | Suíte completa |
| `Testes.exe --so "522,interface"` | Só os grupos com esses prefixos |
| `Testes.exe --longo` | Versão demorada, com muitos reinícios |
| `Testes.exe --decisoes saida.txt` | Decisões com entradas fixas, para comparar duas versões |
| `Testes.exe --decisoes-estudos saida.txt` | A mesma comparação com todos os estudos ligados e uma cadeia que falha |
| `Testes.exe --decisoes-motor saida.txt` | A mesma, com as opções do motor ligadas. Só a linha `CHAVE` pode mudar |
| `Testes.exe --consumo 120` | Tela, CPU, memória e disco dos estudos em 120 minutos simulados |
| `Testes.exe --capturas pasta` | Imagens das telas com dados fictícios |
| `Testes.exe --desempenho` | Tempos de tela e de ciclo |

| Arquivo | Cobre |
|---|---|
| `Resistencia`, `LivrosAntigos` | Falhas, reinício, gravação e carteiras antigas |
| `Build521`, `Revisao521`, `Validacao521` | Funil, custos, exportação e regras das 72 horas |
| `Build522`, `Revisao522`, `Revisao524` | Cotações, confirmação, quarentena e fichas |
| `Operacoes521` | Operações da 521 como regressão permanente |
| `Portfolio524` | PnL geral, abas e cartão sobre vídeo. Usa os vídeos fictícios de `tests/midia/` |
| `Social523`, `Build524*`, `Integracao*` | Social, portfólio, cartão, relatórios, laboratório e conjunto |
| `Build530Cartao` | Cartão ZIKAO: textos, desenho, privacidade, moeda, estilo antigo, totais, redes, editor e vídeo |
| `Interface`, `Decisoes` | Telas e comparação de decisões |
| `InterfaceZikao` | Marca, F12, pausas, navegação, janelas pequenas e telas vazias. `--janela pasta` abre a janela com a escala real do Windows |
| `Atualizador`, `tests/atualizador/` | Troca do atualizador pelo programa, e o atualizador inteiro no Windows, com servidor local e chave de teste |
| `ContratosP1`, `IntegracaoP1` e os de cada frente | Rodada P1. Grupos `p1 `. Os `p1 conjunto` ligam tudo ao mesmo tempo |
| `ContratosP11`, `IntegracaoP11`, `Integridade11`, `Saidas*`, `DescobertaPlano*`, `Custos*`, `Prontidao*` | Rodada P1.1. Grupos `p1.1 `. A conta dos custos tem uma referência à parte em `tests/referencia/` |
| `ContratosP0`, `RiscoRug*`, `CadeiaCarteiras`, `Rpc*`, `HorariosCadeia`, `Aprendizado`, `IntegracaoP0` | Estudos da rodada P0, por frente e em conjunto |

**No Linux** dá para compilar com Mono (`mcs -langversion:5`) e rodar com `xvfb-run`. É preciso um stub de `System.Windows.Automation`, que não está no repositório. A prova que vale é a do Windows.

## Armadilhas

- **Hora que vem da rede** (bloco, candle, criação do pool) se compara com `WorldClock`, em `84-RelogioMundial.cs`, nunca com `DateTime.UtcNow` puro. Horas criadas no programa continuam comparadas entre si.
- **`using` vale para todos.** Ao juntar os arquivos, um `using System.Threading` torna `Timer` ambíguo. Compile o arquivo junto, não só os separados.
- **`71-Funil.cs` repete a ordem do motor** para explicar bloqueios. Regra nova entra nos dois lugares, e um teste compara.
- **Três campos sem efeito como filtro:** `agentLiq`, `agentVol` e `autoScore` só entram na chave de configuração. Os filtros reais vêm de `PaperProfile`, em `05-Perfis.cs`.
- **`--self-test` abre uma janela** e trava um script. Use `--self-test-quiet`.
- **Relógio do Windows anda de 15 em 15 ms.** Testes precisam de pausa entre cotações.
- **Registros abertos** exigem `FileShare.ReadWrite` na leitura.
- **O servidor de teste do Windows recusa** trechos de endereço acima de 260 caracteres.
- **Grupos de teste dividem um processo**, então estado estático vaza de um para outro. O servidor simulado também: limpe os pools antes de cada caso. Opções do motor terminam com `P11Clean()`.
- **O diário recria o que o teste apagou.** Para simular uma instalação nova, apague também os `.diario`.
- **Uma versão antiga não conhece a prova de equivalência de um código mais novo.** Ao voltar, ela abre a coorte dela. Ver [VALIDATION](VALIDATION.md#rodada-p11).
- **Ouvinte de registro roda na thread de quem gravou.** Copie e saia em menos de 1 ms. Regras em [CONTRACTS-P1](CONTRACTS-P1.md#peças-novas).
- **Teste que conta pedidos** precisa isolar os outros estudos, porque eles dividem o mesmo acesso web.
- **Um push cancela a verificação em curso** do mesmo PR.
- **`Atualizador.ps1` é só ASCII e sem CR.** O PowerShell 5.1 lê o arquivo sem BOM. Existe em três cópias (pasta, `src/140` e ZIP), e testes comparam as três.
- **`csc` está nos dois workflows.** Alterar `publicar.yml` na `main` inicia uma publicação.
- **O teste do PR não bloqueia o merge**, porque a `main` não exige a verificação.
