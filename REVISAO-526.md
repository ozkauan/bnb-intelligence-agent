# Build 526

**Publicada em 28/12/2026**, pelo PR 27 (`c0e001a`), com autorização do Kauan. Paper Mode. Base: `main` na build 525 (`0120187`).

## 1. O que entra

| Parte | PR | Commit |
|---|---|---|
| Histórico permanente, dois indicadores de validação e exportações conferidas | [23](https://github.com/ozkauan/bnb-intelligence-agent/pull/23) | `e235f87` |
| Rejeições do Shadow e comparação entre versões | [18](https://github.com/ozkauan/bnb-intelligence-agent/pull/18) | `2b79b3d` |
| Estudo da proteção das saídas | [24](https://github.com/ozkauan/bnb-intelligence-agent/pull/24) | `9bae264` |
| Memória do projeto e [relatório da rodada](REVISAO-RODADA-ESTRUTURAL.md), terceira versão, sem alteração | [20](https://github.com/ozkauan/bnb-intelligence-agent/pull/20) | `d1c15fc` |

**Fora:** PRs 16, 17, 19 e 22. Nenhuma estratégia, stop, alvo, filtro ou critério mudou. O motor segue V7.4 e a entrada, US$ 5. Os estudos experimentais vêm desligados.

## 2. Diferença para o commit aprovado

O ChatGPT aprovou `f06ad6b`. **O programa difere dele em dois pontos. O ChatGPT aprovou os dois na auditoria final:**

1. **Número da build,** em `src/19-JanelaEstado.cs`.
2. **Correção de um defeito que o número 525 escondia** (`e235f87`, no PR 23), quase toda em `src/18-JanelaHistorico.cs`. Em `src/40-Compatibilidade.cs`, só a visibilidade de uma tabela mudou.

| | |
|---|---|
| Defeito | A tabela de versões conhecia a 525, mas não a própria 526. Se `ultima-execucao-v1.json` e a cópia `.bak` ficassem ilegíveis, a abertura seguinte criava uma coorte nova, e a observação acumulada recomeçava |
| Alcance | Raro. Só a contagem da validação. Carteiras, operações e histórico não eram afetados |
| Correção | Cada sessão grava no histórico permanente a identificação do próprio código e a raiz da coorte. Sem o arquivo de controle, a abertura usa esse registro. Sem registro coerente, continua valendo coorte nova |
| Teste | `526 controle perdido`, que não depende do número da build. Também conferido na migração real: 40 h mantidas |

Nos testes, `tests/Historico526.cs` ganhou esse caso, e a posição que atravessa versões agora exige exatamente as builds 521, 525 e a atual. Antes contava duas, porque a versão testada se chamava 525.

Fora do código, mudaram `release-version.txt` (526) e documentos. Para conferir:

```bash
git diff f06ad6b -- src tests juntar.ps1 .github release-version.txt
```

## 3. Evidências

| Prova | Resultado |
|---|---|
| Contrato de compatibilidade | Decisão `e40193a7311eaaef`, contagem `18823eeb06489e39`, estudo `012cf2bfe8837a00`. Iguais aos de `f06ad6b`: o número da build não entra no hash |
| Decisões contra a 525 | 84.076 linhas idênticas |
| Suíte completa no Windows e no Linux | O resultado do commit final fica na descrição do PR |
| Tamanho do pacote | 1.604.286 bytes, conferido no canal `updates`. O limite do atualizador é 2.097.152 |

**Migração.** O código publicado da 525 gravou pastas fictícias, e a 526 abriu cópias delas:

| Situação | Estabilidade seguida | Carteira e posição aberta |
|---|---|---|
| 525 com 40 h, fechada normalmente | Continua com 40 h | Iguais |
| 525 com 73 h, fechada normalmente | Aparece como concluída | Iguais |
| 525 com 73 h, reaberta antes de atualizar | Recomeça, e a 526 não mostra a conclusão da 525 | Iguais |
| 525 caiu | Recomeça | Iguais |
| Outros parâmetros | Recomeça em outra coorte | Iguais |
| 526 com os arquivos de controle ilegíveis | Recomeça. A observação acumulada de 40 h continua | Iguais |
| **Volta da 526 para a 525** | Recomeça na 525 | Iguais. A pasta `historico/` não muda |
| 526 de novo, depois da volta | Recomeça | Iguais |

**Não testado:** atualização no computador do Kauan, rede real por tempo longo e o `Restaurar-versao.cmd` com a 526.

## 4. Como publicar sem versão parcial

1. Só este PR vai para a `main`, em **um único merge** (squash). Ele já traz o código e o número 526.
2. Os PRs 23, 18, 24, 20 e 26 **não são mesclados**. São fechados depois da publicação, com referência a este.
3. Proteção extra: o workflow recusa número igual ou menor que o publicado. Os PRs separados ainda têm 525, então um merge por engano não chegaria aos usuários.
4. Antes do merge, a `main` precisa continuar em `0120187`, e o Windows precisa ter passado no commit exato.
5. Depois, conferir no canal `updates` a versão, o tamanho e o hash.

## 5. Como atualizar a 525

Faça só depois do aviso de que a 526 está no canal.

**O melhor momento é depois que a 525 concluir as 72 horas.** Atualizar antes deve preservar a contagem, mas isso só foi provado com dados fictícios.

1. Na 525, anote o saldo, as posições abertas e as horas da validação. Exporte o diagnóstico em **Diagnósticos**.
2. Não mude nenhum parâmetro. Feche pelo X da janela e espere fechar. Não use o Gerenciador de Tarefas nem reabra a 525. **A partir daqui você tem 30 minutos** para manter a contagem seguida.
3. Aperte `Win+R`, abra `%LOCALAPPDATA%` e copie a pasta `BNBIntelligenceAgentV2` inteira para outro lugar.
4. Copie também a pasta do aplicativo, onde ficam `Agent.cs` e `BNB-Intelligence.exe`.
5. Abra o programa como sempre. O atualizador baixa, confere a assinatura, compila, testa e abre a 526. Se algo falhar, ele abre a 525 e nada se perde.
6. Confira **BUILD 526**, o saldo e as posições. Em **Diagnósticos > Estabilidade**, confira as horas.
7. Ligue o Auto Paper, se usava. Ele sempre abre desligado.

Se passar dos 30 minutos ou houver uma queda, a estabilidade seguida recomeça. A observação acumulada e o histórico continuam. Nenhuma das duas prova rentabilidade.

## 6. Como voltar à 525

1. Feche a 526 e copie a pasta de dados outra vez.
2. Execute `Restaurar-versao.cmd`, na pasta do aplicativo.
3. Confira **BUILD 525**, o saldo e as posições.

- As operações feitas na 526 são mantidas, e o histórico permanente fica guardado, sem uso.
- A contagem de 72 horas recomeça na 525.
- O atualizador não reinstala a 526. A correção sairia como 527.
- Se o `Restaurar-versao.cmd` falhar, use a cópia do passo 4. Ao abrir por ela, o atualizador pode instalar a 526 de novo, então desligue a internet antes.
- Só restaure a cópia da pasta de dados se uma carteira estiver errada. Isso apaga o que foi feito depois da cópia.
